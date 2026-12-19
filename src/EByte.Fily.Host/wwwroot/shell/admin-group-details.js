// The details dialog of one group: all its members with their storage, with a filter.

import { icons, element, icon, collapsible, plural } from "./admin-plugins-parts.js";
import { userIcons, formatSize, avatar, quotaBar, quotaText, request } from "./admin-users-parts.js";

// page: the Users and groups page.
export async function showGroup(page, group) {
  let members;
  try {
    members = await request(`/api/admin/groups/members?name=${encodeURIComponent(group.name)}`);
  } catch (error) {
    page._error = error.message;
    page._render();
    return;
  }
  const titleId = "group-dialog-title";
  const list = element("div", { className: "members" });
  const draw = query => list.replaceChildren(...members.filter(m => m.name.toLowerCase().includes(query) || m.email?.toLowerCase().includes(query)).map(m =>
    element("div", {},
      element("span", { className: "who" }, avatar(m.name, 28), element("span", { className: "fy-truncate", style: "font-weight: 500", textContent: m.name })),
      quotaBar(m, `Storage of ${m.name}`),
      quotaText(m, false))));
  const input = element("input", { className: "fy-input", placeholder: "Filter members", ariaLabel: "Filter members" });
  input.addEventListener("input", () => draw(input.value.trim().toLowerCase()));
  draw("");

  const dialog = element("dialog", { className: "fy fy-dialog", style: "padding: 0; width: 680px", onclose: () => dialog.remove() },
    element("div", { className: "fy-dialog__head", style: "gap: 12px; align-items: flex-start" },
      element("div", { className: "who", style: "flex: 1" },
        element("span", { className: "fy-avatar", style: "width: 44px; height: 44px; border-radius: var(--radius-md); flex: none" }, icon(userIcons.users, "width: 18px; height: 18px")),
        element("div", { style: "min-width: 0" },
          element("div", { className: "who-name" }, element("h2", { className: "fy-dialog__title fy-truncate", id: titleId, textContent: group.name }),
            group.isAdminGroup ? element("span", { className: "fy-badge fy-badge--admin" }, icon(userIcons.shield, "width: 12px; height: 12px"), "Admin group") : null),
          element("div", { className: "who-mail", textContent: `${plural(members.length, "member")} · ${formatSize(group.usedBytes)}` }))),
      element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon", ariaLabel: "Close", title: "Close", onclick: () => dialog.close() }, icon(icons.close))),
    element("div", { className: "fy-dialog__body", style: "max-height: 70vh; overflow: auto" },
      collapsible("Members", new Set(), element("div", { className: "fy-stack", style: "gap: 8px" },
        element("div", { className: "fy-row", style: "justify-content: flex-end" },
          element("label", { className: "filter" }, icon(icons.filter), input, element("span", {}, element("kbd", { textContent: "Ctrl" }), element("kbd", { textContent: "F" })))),
        list), { muted: false, gap: 10 })),
    element("div", { className: "fy-dialog__foot" }, element("button", { className: "fy-btn fy-btn--secondary", textContent: "Close", onclick: () => dialog.close() })));
  dialog.setAttribute("aria-labelledby", titleId);
  page.shadowRoot.append(dialog);
  dialog.showModal();
}
