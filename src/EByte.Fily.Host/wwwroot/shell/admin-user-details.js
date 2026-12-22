// The details dialog of one account: identity, storage with the quota popover, technical details,
// and disabling or enabling the account (at once, after a confirmation for disabling).

import { icons, element, icon, collapsible, copyButton, code, disabledButton } from "./admin-plugins-parts.js";
import { userIcons, formatSize, formatDate, avatar, request } from "./admin-users-parts.js";

const GB = 1024 ** 3;
const quotaUnits = { MB: 1024 ** 2, GB, TB: 1024 ** 4 };
const splitColors = { filesBytes: "var(--primary)", trashBytes: "var(--warning)", uploadBytes: "var(--ink-muted)" };

function dialogShell(root, titleId, head, body, foot, width) {
  const dialog = element("dialog", { className: "fy fy-dialog", style: `padding: 0; width: ${width}px; overflow: visible`, onclose: () => dialog.remove() },
    element("div", { className: "fy-dialog__head", style: "gap: 12px; align-items: flex-start" }, ...head),
    element("div", { className: "fy-dialog__body", style: "max-height: 70vh; overflow: auto" }, ...body),
    element("div", { className: "fy-dialog__foot" }, ...foot));
  dialog.setAttribute("aria-labelledby", titleId);
  root.append(dialog);
  dialog.showModal();
  return dialog;
}

function facts(rows) {
  return element("dl", { className: "facts" }, ...rows.flatMap(([label, value]) => [element("dt", { textContent: label }), element("dd", {}, value)]));
}

function formatDateTime(text) {
  const date = new Date(text);
  const time = date.toLocaleTimeString(undefined, { hour: "2-digit", minute: "2-digit" });
  return date.toDateString() === new Date().toDateString() ? `Today, ${time}` : `${formatDate(text)}, ${time}`;
}

// The first five groups, then "+N more" that shows the rest in place.
function groupChips(groups) {
  if (groups.length === 0) {
    return element("span", { className: "muted", textContent: "None" });
  }
  const chips = groups.map(g => element("span", { className: "fy-role", textContent: g }));
  const hidden = chips.splice(5);
  if (hidden.length > 0) {
    const more = element("button", { className: "fy-role", textContent: `+${hidden.length} more`, onclick: () => more.replaceWith(...hidden) });
    chips.push(more);
  }
  return element("span", { className: "chips" }, ...chips);
}

function headBadge(user) {
  if (user.isDisabled) {
    return element("span", { className: "fy-badge fy-badge--neutral", textContent: "Disabled" });
  }
  if (user.quotaBytes !== null && user.storage.totalBytes >= user.quotaBytes) {
    return element("span", { className: "fy-badge fy-badge--danger", textContent: "Over quota" });
  }
  return user.isNearQuota ? element("span", { className: "fy-badge fy-badge--warning", textContent: "Near quota" }) : null;
}

// The quota as it would apply: { kind, bytes } with bytes null for no limit.
function effective(choice, defaultQuotaBytes) {
  return choice.kind === "Default" ? defaultQuotaBytes : choice.kind === "NoLimit" ? null : choice.bytes;
}

function quotaPopover(anchor, user, choice, defaultQuotaBytes, onApply) {
  // A second click on the quota button leaves the open popover alone.
  if (anchor.closest("dialog").querySelector("form.popover")) {
    return;
  }
  const used = user.storage.totalBytes;
  const custom = choice.kind === "Custom" ? choice.bytes : user.quotaBytes ?? defaultQuotaBytes ?? 50 * GB;
  const unit = custom >= quotaUnits.TB && custom % quotaUnits.TB === 0 ? "TB" : custom < GB ? "MB" : "GB";
  const number = element("input", { type: "number", min: "0", step: "any", ariaLabel: "Custom quota", value: String(+(custom / quotaUnits[unit]).toFixed(2)) });
  const units = element("select", { ariaLabel: "Unit" }, ...Object.keys(quotaUnits).map(u => element("option", { value: u, textContent: u, selected: u === unit })));
  const warning = icon(icons.warning);
  const field = element("span", { className: "qinput" }, warning, number, element("span", { className: "qunit" }, units, icon(icons.chevron)));
  const radio = kind => element("input", { type: "radio", name: "quota", value: kind, checked: choice.kind === kind });
  const radios = { Default: radio("Default"), Custom: radio("Custom"), NoLimit: radio("NoLimit") };
  const failure = element("p", { className: "fy-help", role: "alert", style: "margin: 0; color: var(--danger)" });
  const apply = element("button", { className: "fy-btn fy-btn--primary fy-btn--sm", textContent: "Apply" });
  const customBytes = () => Math.round(Number(number.value) * quotaUnits[units.value]);
  const update = () => {
    const low = radios.Custom.checked && number.value !== "" && customBytes() < used;
    field.classList.toggle("qinput--warning", low);
    anchor.style.borderColor = low ? "var(--warning)" : "";
    warning.style.display = low ? "" : "none";
    field.title = low ? `Lowering the quota below ${formatSize(used)} blocks new uploads.` : "";
  };
  number.addEventListener("input", () => { radios.Custom.checked = true; update(); });
  units.addEventListener("change", update);
  Object.values(radios).forEach(r => r.addEventListener("change", update));
  const close = () => { popover.remove(); anchor.style.borderColor = ""; removeEventListener("keydown", onKey, true); };
  const onKey = e => { if (e.key === "Escape") { e.preventDefault(); e.stopPropagation(); close(); } };
  addEventListener("keydown", onKey, true);
  // On the dialog itself, which does not clip, so the popover may reach past the dialog's scrolling body.
  const host = anchor.closest("dialog");
  const anchorBox = anchor.getBoundingClientRect();
  const hostBox = host.getBoundingClientRect();
  // Apply saves at once; a refused quota keeps the popover open with the reason under the field.
  const submit = async e => {
    e.preventDefault();
    const kind = Object.keys(radios).find(k => radios[k].checked);
    if (kind === "Custom" && (number.value === "" || customBytes() < 0)) {
      number.focus();
      return;
    }
    apply.disabled = true;
    try {
      await onApply(kind === "Custom" ? { kind, bytes: customBytes() } : { kind, bytes: null });
      close();
    } catch (error) {
      failure.textContent = error.message;
      apply.disabled = false;
    }
  };
  const popover = element("form", { className: "popover", style: `top: ${anchorBox.bottom - hostBox.top + 6}px; left: ${anchorBox.left - hostBox.left}px`, onsubmit: submit },
    element("span", { className: "popover-title", textContent: "Quota" }),
    element("label", { className: "opt" }, radios.Default, element("span", {}, "Default ",
      element("span", { className: "fy-muted", textContent: `(${defaultQuotaBytes === null ? "no limit" : formatSize(defaultQuotaBytes)})` }))),
    element("label", { className: "opt" }, radios.Custom, "Custom", field),
    failure,
    element("label", { className: "opt" }, radios.NoLimit, "No limit"),
    element("div", { className: "fy-row popover-actions" },
      element("button", { type: "button", className: "fy-btn fy-btn--secondary fy-btn--sm", textContent: "Cancel", onclick: close }),
      apply));
  update();
  host.append(popover);
  // Closing the dialog with the popover open closes the popover too, and drops its Escape handler.
  host.addEventListener("close", close, { once: true });
  (radios.Custom.checked ? number : radios[choice.kind]).focus();
}

function storageSection(user, choice, defaultQuotaBytes, openPopover) {
  const used = user.storage.totalBytes;
  const limit = effective(choice, defaultQuotaBytes);
  const label = limit === null ? "No limit" : formatSize(limit);
  const source = choice.kind === "Default" ? "Default" : choice.kind === "Custom" ? "Custom" : null;
  const button = element("button", { type: "button", className: "fy-btn fy-btn--secondary fy-btn--sm", ariaHasPopup: "dialog", style: "gap: 4px" },
    element("span", { style: "font-weight: 600", textContent: label }), source ? element("span", { className: "muted", textContent: `· ${source}` }) : null,
    icon(icons.chevron, "width: 14px; height: 14px"));
  button.onclick = () => openPopover(button);
  const scale = Math.max(limit ?? used, used, 1);
  const parts = Object.entries(splitColors).map(([key, color]) => element("i", { style: `width: ${user.storage[key] / scale * 100}%; background: ${color}` }));
  const legend = [["Files", "filesBytes"], ["Trash", "trashBytes"], ["Unfinished uploads", "uploadBytes"]].map(([text, key]) =>
    element("span", {}, element("i", { style: `background: ${splitColors[key]}` }), `${text} ${formatSize(user.storage[key])}`));
  return element("div", { className: "fy-stack", style: "gap: 10px" },
    element("div", { className: "fy-row", style: "justify-content: space-between; gap: 8px" },
      element("span", { className: "fy-row", style: "gap: 8px" }, element("span", { style: "font-size: 20px; font-weight: 600", textContent: formatSize(used) }), element("span", { className: "muted", textContent: "of" }), button),
      limit === null ? null : element("span", { className: "muted", style: limit < used ? "color: var(--danger)" : "", textContent: limit < used ? `${formatSize(used - limit)} over` : `${formatSize(limit - used)} free` })),
    element("div", { className: "split", role: "img", ariaLabel: legend.map(l => l.textContent).join(", ") }, ...parts),
    element("div", { className: "legend" }, ...legend));
}

function confirmDisable(root, user, onConfirm) {
  const titleId = `disable-${user.id}`;
  let dialog;
  dialog = dialogShell(root, titleId,
    [element("h2", { className: "fy-dialog__title", id: titleId }, "Disable ", element("span", { className: "fy-truncate", textContent: user.name }), "?")],
    [element("p", { style: "margin: 0", textContent: `${user.name} cannot sign in or use Fily until an administrator enables the account again. Files and shares stay.` })],
    [
      element("button", { className: "fy-btn fy-btn--secondary", textContent: "Cancel", onclick: () => dialog.close() }),
      element("button", { className: "fy-btn fy-btn--danger", textContent: "Disable account", onclick: () => { dialog.close(); onConfirm(); } }),
    ],
    440);
}

// page: the Users and groups page; reload() refreshes it after a change.
export async function showUser(page, userId) {
  let user;
  let plugins;
  try {
    [user, plugins] = await Promise.all([request(`/api/admin/users/${userId}`), request("/api/admin/plugins").catch(() => [])]);
  } catch (error) {
    page._error = error.message;
    page._render();
    return;
  }
  const closed = new Set(["Technical details"]);
  const titleId = `user-${user.id}`;
  const defaultQuotaBytes = page._summary.defaultQuotaBytes;
  let choice = { kind: user.quota, bytes: user.quota === "Custom" ? user.quotaBytes : null };
  const error = element("p", { className: "fy-help", role: "alert", style: "margin: 0; color: var(--danger)" });
  const badge = element("span", {}, headBadge(user) ?? "");
  const storage = element("div");
  const applyQuota = async next => {
    user = await request(`/api/admin/users/${user.id}/quota`, { method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(next) });
    choice = next;
    drawStorage();
    badge.replaceChildren(headBadge(user) ?? "");
    page.reload();
  };
  const drawStorage = () => storage.replaceChildren(storageSection(user, choice, defaultQuotaBytes, anchor => quotaPopover(anchor, user, choice, defaultQuotaBytes, applyQuota)));
  drawStorage();

  const act = async (path, init) => {
    try {
      await request(path, init);
      dialog.close();
      await page.reload();
    } catch (failure) {
      error.textContent = failure.message;
    }
  };

  const plugin = plugins.find(p => p.key === user.signInPluginKey);
  const self = user.id === window.fily.user.id;
  const firstName = user.name.split(/\s+/)[0];
  const status = user.isDisabled
    ? element("button", { className: "fy-btn fy-btn--secondary", onclick: () => act(`/api/admin/users/${user.id}/enable`, { method: "POST" }) }, icon(userIcons.check, "width: 16px; height: 16px"), "Enable account")
    : self
      ? disabledButton("Disable account", element("span", { className: "fy-row", style: "gap: 6px; flex-wrap: nowrap" }, icon(icons.ban, "width: 16px; height: 16px"), "Disable account"), "You cannot disable your own account.", "", true)
      : element("button", { className: "fy-btn fy-btn--danger", onclick: () => confirmDisable(page.shadowRoot, user, () => act(`/api/admin/users/${user.id}/disable`, { method: "POST" })) }, icon(icons.ban, "width: 16px; height: 16px"), "Disable account");

  const dialog = dialogShell(page.shadowRoot, titleId,
    [
      element("div", { className: "who", style: "flex: 1" }, avatar(user.name, 44),
        element("div", { style: "min-width: 0" },
          element("div", { className: "who-name" }, element("h2", { className: "fy-dialog__title fy-truncate", id: titleId, textContent: user.name }),
            user.isAdmin ? element("span", { className: "fy-badge fy-badge--admin", textContent: "Admin" }) : null, badge),
          element("div", { className: "who-mail fy-truncate", textContent: user.email ?? "" }))),
      element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon", ariaLabel: "Close", title: "Close", onclick: () => dialog.close() }, icon(icons.close)),
    ],
    [
      user.isDisabled ? element("div", { className: "notice" }, icon(icons.ban, "width: 16px; height: 16px"), `This account is disabled: ${firstName} cannot sign in. Files and shares stay.`) : null,
      collapsible("Identity", closed, element("div", { className: "fy-stack", style: "gap: 10px" },
        facts([["Member since", formatDate(user.created)], ["Last active", formatDateTime(user.lastActive)], ["Groups", groupChips(user.groups)]]),
        element("div", { className: "notice" }, icon(icons.lock, "width: 14px; height: 14px"), "Name, email and groups come from the identity provider and update at each sign-in.")),
      { muted: false, gap: 10 }),
      collapsible("Storage", closed, storage, { muted: false, gap: 10 }),
      collapsible("Technical details", closed, facts([
        ["Signed in with", plugin
          ? element("a", { className: "fy-role", href: `/admin/plugins?q=${encodeURIComponent(plugin.key)}`, title: `Show ${plugin.name} on the Plug-ins page`, textContent: plugin.name, onclick: () => dialog.close() })
          : code(user.signInPluginKey)],
        ["External ID", element("span", { className: "fy-row", style: "gap: 4px; flex-wrap: nowrap" }, code(user.externalId), copyButton("Copy external ID", user.externalId))],
      ]), { muted: false, gap: 10 }),
      error,
    ].filter(Boolean),
    [
      element("span", { style: "margin-right: auto" }, status),
      element("button", { className: "fy-btn fy-btn--primary", textContent: "Done", onclick: () => dialog.close() }),
    ],
    680);
}
