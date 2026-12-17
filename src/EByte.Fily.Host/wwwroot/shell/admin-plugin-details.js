// The details dialog of one plug-in and the confirmation that lists what an unload takes along.

import { icons, element, icon, collapsible, ruleTag, copyButton, code, stateOf, stateBadge, disabledButton } from "./admin-plugins-parts.js";

const dotColors = { Loaded: "var(--success)", Failed: "var(--danger)", Leaked: "var(--warning)" };

function dialogShell(root, titleId, head, body, foot, width = 560) {
  const dialog = element("dialog", { className: "fy fy-dialog", style: `padding: 0; width: ${width}px`, onclose: () => dialog.remove() },
    element("div", { className: "fy-dialog__head", style: "gap: 8px" }, ...head),
    element("div", { className: "fy-dialog__body", style: "max-height: 70vh; overflow: auto" }, ...body),
    element("div", { className: "fy-dialog__foot" }, ...foot));
  dialog.setAttribute("aria-labelledby", titleId);
  root.append(dialog);
  dialog.showModal();
  return dialog;
}

function facts(rows) {
  return element("dl", { className: "facts" }, ...rows.filter(Boolean).flatMap(([label, value]) => [element("dt", { textContent: label }), element("dd", {}, value)]));
}

function withCopy(label, text) {
  return element("span", { className: "fy-row", style: "gap: 4px; flex-wrap: nowrap" }, code(text), copyButton(`Copy ${label}`, text));
}

function contracts(list) {
  return list.length === 0
    ? element("span", { style: "color: var(--ink-muted)", textContent: "None" })
    : element("span", { className: "fy-stack", style: "gap: 4px; align-items: flex-start" }, ...list.map(c => code(`${c.name} · ${c.version}`)));
}

function instanceState(instance) {
  if (instance.state === "Leaked") {
    return "Memory not freed";
  }
  return instance.state === "Loaded" && instance.loadedSince
    ? `Loaded since ${new Date(instance.loadedSince).toLocaleTimeString([], { hour: "2-digit", minute: "2-digit" })}`
    : instance.state;
}

function instances(plugin) {
  return element("div", { className: "list" }, ...plugin.instances.map(i =>
    element("div", {},
      element("div", { className: "fy-row", style: "gap: 8px; justify-content: space-between; flex-wrap: nowrap" },
        element("span", { className: "fy-row", style: "gap: 8px; flex-wrap: nowrap; min-width: 0" },
          element("span", { style: `width: 8px; height: 8px; border-radius: 50%; flex: none; background: ${dotColors[i.state] ?? "var(--ink-subtle, var(--ink-muted))"}` }),
          element("span", { className: "fy-truncate", textContent: i.instance })),
        element("span", { style: "color: var(--ink-muted); white-space: nowrap", textContent: instanceState(i) })),
      i.error ? element("div", { style: "color: var(--danger); font-size: 12px; line-height: 16px; margin-top: 2px", textContent: i.error }) : null)));
}

function needTag(need) {
  return ruleTag(need.kind === "Required" ? need.cardinality : need.kind);
}

// Each role links to the Roles view, filtered to it; the plug-ins that fill a need sit on the right.
function roles(page, dialog, plugin) {
  const showRole = role => {
    dialog.close();
    page.showRole(role.key);
  };
  const row = (role, tag, right) => element("div", {},
    element("div", { className: "fy-row", style: "gap: 8px" },
      element("button", { className: "link", textContent: role.name, onclick: () => showRole(role) }),
      code(role.key),
      right ? element("span", { style: "margin-left: auto" }, right) : null),
    element("div", { className: "rules" }, tag));
  const providedBy = need => {
    if (need.providedBy.length > 0) {
      return element("span", { className: "chips" }, ...need.providedBy.map(p => element("button", { className: "fy-role fy-role--provides", textContent: p.name, title: `Show details of ${p.name}`, onclick: () => { dialog.close(); page.openDetails(p.key); } })));
    }
    return need.kind === "Required"
      ? element("span", { className: "fy-role fy-role--missing" }, icon(icons.warning, "width: 12px; height: 12px"), "Missing")
      : element("span", { className: "fy-role fy-role--optional", textContent: "None" });
  };
  return element("div", { className: "list" },
    element("div", { className: "list-head" }, element("span", { textContent: "Provides" })),
    ...(plugin.provides.length === 0
      ? [element("div", { style: "color: var(--ink-muted)", textContent: "No role." })]
      : plugin.provides.map(r => row(r, ruleTag(r.cardinality), null))),
    element("div", { className: "list-head" }, element("span", { textContent: "Needs" }), element("span", { textContent: "Provided by" })),
    ...(plugin.needs.length === 0
      ? [element("div", { style: "color: var(--ink-muted)", textContent: "No role." })]
      : plugin.needs.map(n => row(n, needTag(n), providedBy(n)))));
}

// page: the plug-ins page, which knows how to change a plug-in and which actions are allowed.
export function showDetails(page, plugin) {
  const state = stateOf(plugin);
  const titleId = `details-${plugin.id}`;
  const closed = page._detailsClosed;
  const technical = plugin.technical;
  let dialog;
  const act = (label, path, action) => {
    const reason = page.actionBlocked(plugin, state, action);
    const content = [icon(path, "width: 16px; height: 16px"), label];
    return reason
      ? disabledButton(label, element("span", { className: "fy-row", style: "gap: 6px; flex-wrap: nowrap" }, ...content), reason, "", true)
      : element("button", { className: "fy-btn fy-btn--secondary", onclick: () => { dialog.close(); page.act(plugin, action); } }, ...content);
  };
  dialog = dialogShell(page.shadowRoot, titleId,
    [
      element("div", { className: "fy-row", style: "gap: 10px; flex: 1; min-width: 0; flex-wrap: nowrap" },
        element("h2", { className: "fy-dialog__title fy-truncate", id: titleId, textContent: plugin.name }),
        stateBadge(state)),
      element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon", ariaLabel: "Close", title: "Close", onclick: () => dialog.close() }, icon(icons.close)),
    ],
    [
      plugin.description ? element("p", { style: "margin: 0", textContent: plugin.description }) : null,
      facts([
        ["Key", withCopy("key", plugin.key)],
        plugin.version ? ["Version", plugin.version] : null,
        plugin.authors ? ["Author", plugin.authors] : null,
        ["Signature", element("span", { style: "color: var(--ink-muted)", textContent: "Not signed" })],
      ]),
      plugin.instances.length > 0 ? collapsible("Instances", closed, instances(plugin), { muted: false, count: plugin.instances.length, gap: 8 }) : null,
      collapsible("Roles", closed, roles(page, { close: () => dialog.close() }, plugin), { muted: false, gap: 8 }),
      collapsible("Technical details", closed, facts([
        ["Id", withCopy("id", plugin.id)],
        ["Stage", code(plugin.stage)],
        ["Location", code(technical.location)],
        technical.mainAssembly ? ["Main assembly", code(technical.mainAssembly)] : null,
        technical.targetFramework ? ["Target framework", code(technical.targetFramework)] : null,
        ["Contracts provided", contracts(technical.contractsProvided)],
        ["Contracts used", contracts(technical.contractsUsed)],
      ]), { muted: false, gap: 8 }),
    ].filter(Boolean),
    [
      element("span", { className: "fy-row", style: "gap: 8px; margin-right: auto" },
        plugin.settingsSection && plugin.loaded ? element("a", { className: "fy-btn fy-btn--secondary", style: "text-decoration: none", href: `/admin/settings?section=${encodeURIComponent(plugin.settingsSection)}`, onclick: () => dialog.close() }, icon(icons.settings, "width: 16px; height: 16px"), "Settings") : null,
        plugin.loaded ? act("Reload", icons.reload, "reload") : null,
        act(plugin.loaded ? "Unload" : "Load", icons.power, plugin.loaded ? "unload" : "load")),
      element("button", { className: "fy-btn fy-btn--secondary", textContent: "Close", onclick: () => dialog.close() }),
    ],
    680);
}

// The plug-in on top, everything that goes with it below, each edge labelled with the role it needs.
function tree(plugin) {
  const children = new Map();
  for (const dependent of plugin.dependents) {
    children.set(dependent.parent, [...(children.get(dependent.parent) ?? []), dependent]);
  }
  const node = name => element("span", { className: "fy-row", style: "gap: 6px; flex-wrap: nowrap" }, icon(icons.power, "width: 14px; height: 14px; color: var(--danger)"), element("span", { style: "font-weight: 500", textContent: name }));
  const branch = (key, seen) => element("ul", { style: "list-style: none; margin: 0; padding-left: 20px; display: flex; flex-direction: column; gap: 6px; border-left: 1px solid var(--border); margin-left: 6px" },
    ...(children.get(key) ?? []).filter(d => !seen.has(d.key)).map(d => element("li", { className: "fy-stack", style: "gap: 6px" },
      element("span", { className: "fy-row", style: "gap: 6px" }, node(d.name), d.role ? element("span", { className: "fy-role", style: "cursor: default", title: `Needs ${d.role}`, textContent: d.role }) : null),
      children.has(d.key) ? branch(d.key, new Set([...seen, d.key])) : null)));
  return element("div", { className: "fy-stack", style: "gap: 6px" }, node(plugin.name), branch(plugin.key, new Set([plugin.key])));
}

export function confirmUnload(page, plugin) {
  const titleId = `unload-${plugin.id}`;
  let dialog;
  dialog = dialogShell(page.shadowRoot, titleId,
    [element("h2", { className: "fy-dialog__title", id: titleId }, "Unload ", element("span", { className: "fy-truncate", textContent: plugin.name }), "?")],
    [element("div", { className: "fy-stack", style: "gap: 8px" }, element("span", { textContent: "These plug-ins are unloaded:" }), tree(plugin))],
    [
      element("button", { className: "fy-btn fy-btn--secondary", textContent: "Cancel", onclick: () => dialog.close() }),
      element("button", { className: "fy-btn fy-btn--danger", textContent: "Unload", onclick: () => { dialog.close(); page.change(plugin, "unload"); } }),
    ],
    480);
}
