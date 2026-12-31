// Administration > Users and groups: summary tiles, the accounts (paged, filtered on the server) and
// the identity provider's groups. Details open in dialogs. The shell loads this module for
// administrators only; the API checks again.

import { icons, pageStyles, element, icon, segmentLabel, plural } from "./admin-plugins-parts.js";
import { userIcons, userStyles, formatSize, formatLastActive, avatar, quotaBar, quotaText } from "./admin-users-parts.js";
import { request } from "./request.js";
import { showUser } from "./admin-user-details.js";
import { showGroup } from "./admin-group-details.js";

const pageSize = 50;
const segments = [["all", "All", s => s.users], ["admins", "Admins", s => s.admins], ["nearQuota", "Near or over quota", s => s.nearQuota], ["disabled", "Disabled", s => s.disabled]];

class AdminUsers extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles, pageStyles, userStyles];
      this._tab = "users";
      this._segment = "all";
      this._query = "";
      this._groupQuery = "";
      void this.reload();
    }
    // Ctrl+F goes to the filter of the open dialog or the page; pressed again there, the browser's own find opens.
    this._onKey = e => {
      const filter = this.shadowRoot.querySelector("dialog[open] .fy-filter input") ?? (this.shadowRoot.querySelector("dialog[open]") ? null : this.shadowRoot.querySelector(".fy-filter input"));
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "f" && filter && this.shadowRoot.activeElement !== filter) {
        e.preventDefault();
        filter.focus();
        filter.select();
      }
    };
    addEventListener("keydown", this._onKey);
  }

  disconnectedCallback() {
    removeEventListener("keydown", this._onKey);
  }

  // Loads the figures and the first page again, after a change in a dialog too.
  async reload() {
    try {
      const [summary, groups] = await Promise.all([request("/api/admin/users/summary"), request("/api/admin/groups")]);
      this._summary = summary;
      this._groups = groups;
      this._error = null;
      await this._loadUsers(false);
    } catch (error) {
      this._error = error.message;
      this._render();
    }
  }

  async _loadUsers(more) {
    const parameters = new URLSearchParams({ segment: this._segment, limit: String(pageSize) });
    if (this._query.trim()) {
      parameters.set("q", this._query.trim());
    }
    if (more && this._nextCursor) {
      parameters.set("cursor", this._nextCursor);
    }
    const asked = parameters.toString();
    this._asked = asked;
    try {
      const page = await request(`/api/admin/users?${asked}`);
      // A newer filter may have been typed meanwhile.
      if (this._asked !== asked) {
        return;
      }
      this._users = more ? [...this._users, ...page.users] : page.users;
      this._nextCursor = page.nextCursor;
      this._error = null;
    } catch (error) {
      this._error = error.message;
    }
    this._render();
  }

  _tile(label, value, note, extra = null, valueStyle = "") {
    return element("div", { className: "fy-panel tile" },
      element("span", { className: "tile-label", textContent: label }),
      element("span", { className: "tile-value", style: valueStyle, textContent: value }),
      element("span", { className: "tile-note", textContent: note }),
      extra);
  }

  _tiles() {
    const s = this._summary;
    const settings = element("a", { className: "fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon", href: "/admin/settings?section=Fily%3AUsers", title: "Change the default quota in Settings", ariaLabel: "Change the default quota in Settings" }, icon(icons.settings));
    return element("div", { className: "tiles" },
      this._tile("Users", String(s.users), [s.admins > 0 ? plural(s.admins, "admin") : null, s.disabled > 0 ? `${s.disabled} disabled` : null].filter(Boolean).join(" · ") || "\u00a0"),
      this._tile("Storage in use", formatSize(s.usedBytes), "Across all users, incl. trash"),
      this._tile("Near or over quota", String(s.nearQuota), "90 % or more of their quota", null, s.nearQuota > 0 ? "color: var(--warning)" : ""),
      this._tile("Default quota", s.defaultQuotaBytes === null ? "No limit" : formatSize(s.defaultQuotaBytes), `Applies to ${plural(s.onDefaultQuota, "user")}`, settings));
  }

  _tabs() {
    const tab = (key, label, path, count) => {
      const button = element("button", { role: "tab", ariaSelected: String(this._tab === key), onclick: () => { this._tab = key; this._render(); } },
        icon(path, "width: 16px; height: 16px"), label, element("span", { className: "count", textContent: String(count) }));
      return button;
    };
    return Object.assign(element("div", { className: "tabs", role: "tablist" },
      tab("users", "Users", userIcons.user, this._summary.users), tab("groups", "Groups", userIcons.users, this._summary.groups)), { ariaLabel: "Users and groups" });
  }

  _filter(placeholder, value, onInput) {
    const input = element("input", { className: "fy-input", placeholder, ariaLabel: placeholder, value });
    input.addEventListener("input", () => onInput(input.value));
    return element("label", { className: "fy-filter" }, icon(icons.filter), input, element("span", {}, element("kbd", { textContent: "Ctrl" }), element("kbd", { textContent: "F" })));
  }

  _groupChips(groups) {
    if (groups.length === 0) {
      return element("span", { className: "muted", textContent: "None" });
    }
    const shown = groups.slice(0, 2);
    return element("span", { className: "chips" }, ...shown.map(g => element("span", { className: "fy-role", textContent: g })),
      groups.length > 2 ? element("span", { className: "fy-role", title: groups.slice(2).join(", "), textContent: `+${groups.length - 2}` }) : null);
  }

  _usersView() {
    const segmentButtons = segments.map(([key, label, count]) => element("button", {
      ariaPressed: String(this._segment === key),
      onclick: () => { this._segment = key; void this._loadUsers(false); },
    }, segmentLabel(`${label} ${count(this._summary)}`)));
    const rows = (this._users ?? []).map(user => {
      const open = () => showUser(this, user.id);
      const row = element("tr", { tabIndex: 0, onclick: open, onkeydown: e => { if (e.key === "Enter") { void open(); } } },
        element("td", {}, element("div", { className: "who" }, avatar(user.name),
          element("div", { style: "min-width: 0" },
            element("div", { className: "who-name" }, element("span", { className: "fy-truncate", textContent: user.name }),
              user.isAdmin ? element("span", { className: "fy-badge fy-badge--admin", textContent: "Admin" }) : null,
              user.isDisabled ? element("span", { className: "fy-badge fy-badge--neutral", textContent: "Disabled" }) : null),
            element("div", { className: "who-mail fy-truncate", textContent: user.email ?? "" })))),
        element("td", {}, this._groupChips(user.groups)),
        element("td", {}, quotaBar(user, `Storage of ${user.name}`), quotaText(user)),
        element("td", { textContent: formatLastActive(user.lastActive) }),
        element("td", { style: "width: 32px; color: var(--ink-muted)" }, icon(userIcons.arrow, "width: 16px; height: 16px")));
      row.ariaLabel = user.name;
      return row;
    });
    return [
      element("div", { className: "fy-row", style: "justify-content: space-between; gap: 12px; flex-wrap: wrap" },
        Object.assign(element("div", { className: "fy-seg", role: "group" }, ...segmentButtons), { ariaLabel: "Show" }),
        this._filter("Filter users", this._query, value => {
          this._query = value;
          clearTimeout(this._typing);
          this._typing = setTimeout(() => this._loadUsers(false), 200);
        })),
      element("div", { style: "overflow-x: auto" }, element("table", { className: "fy-files" },
        element("thead", {}, element("tr", {}, ...["User", "Groups", "Storage", "Last active", ""].map(text => element("th", { textContent: text })))),
        element("tbody", {}, ...rows))),
      this._users?.length === 0 ? element("p", { className: "fy-help", textContent: "No user matches." }) : null,
      this._nextCursor ? element("button", { className: "fy-btn fy-btn--secondary", style: "align-self: center", textContent: "Show more", onclick: () => this._loadUsers(true) }) : null,
    ];
  }

  _groupsView() {
    const query = this._groupQuery.trim().toLowerCase();
    const groups = this._groups.filter(g => g.name.toLowerCase().includes(query));
    const rows = groups.map(group => {
      const open = () => showGroup(this, group);
      return element("tr", { tabIndex: 0, ariaLabel: group.name, onclick: open, onkeydown: e => { if (e.key === "Enter") { void open(); } } },
        element("td", {}, element("div", { className: "who" },
          element("span", { className: "fy-avatar", style: "border-radius: var(--radius-md); flex: none" }, icon(userIcons.users, "width: 16px; height: 16px")),
          element("span", { className: "who-name" }, element("span", { className: "fy-truncate", textContent: group.name }),
            group.isAdminGroup ? element("span", { className: "fy-badge fy-badge--admin" }, icon(userIcons.shield, "width: 12px; height: 12px"), "Admin group") : null))),
        element("td", {}, element("span", { className: "fy-row", style: "gap: 8px" },
          element("span", { className: "avatars" }, ...group.firstMembers.map(m => Object.assign(avatar(m.name, 26), { title: m.name }))),
          String(group.memberCount))),
        element("td", { textContent: formatSize(group.usedBytes) }),
        element("td", { style: "width: 32px; color: var(--ink-muted)" }, icon(userIcons.arrow, "width: 16px; height: 16px")));
    });
    return [
      element("div", { className: "fy-row", style: "justify-content: flex-end" },
        this._filter("Filter groups", this._groupQuery, value => { this._groupQuery = value; this._render(); })),
      element("div", { style: "overflow-x: auto" }, element("table", { className: "fy-files" },
        element("thead", {}, element("tr", {}, ...["Group", "Members", "Storage of members", ""].map(text => element("th", { textContent: text })))),
        element("tbody", {}, ...rows))),
      groups.length === 0 ? element("p", { className: "fy-help", textContent: this._groups.length === 0 ? "No groups yet. They appear once a member signs in." : "No group matches." }) : null,
    ];
  }

  _render() {
    const typing = this.shadowRoot.activeElement?.localName === "input" && !this.shadowRoot.querySelector("dialog[open]");
    const page = element("div", { className: "fy fy-stack" },
      element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "Users and groups" }),
      this._error ? element("p", { className: "fy-help", style: "margin: 0; color: var(--danger)", role: "alert", textContent: this._error }) : null,
      ...(this._summary ? [this._tiles(), this._tabs(), ...(this._tab === "users" ? this._usersView() : this._groupsView())] : []));
    // Dialogs live next to the page, so drawing the page anew leaves an open one alone.
    if (this._page) {
      this._page.replaceWith(page);
    } else {
      this.shadowRoot.prepend(page);
    }
    this._page = page;
    if (typing) {
      const input = this.shadowRoot.querySelector(".fy-filter input");
      input?.focus();
      input?.setSelectionRange(input.value.length, input.value.length);
    }
  }
}

customElements.define("fily-admin-users", AdminUsers);
window.fily.registerNavigation({ path: "/admin/users", label: "Users and groups", icon: userIcons.users, element: "fily-admin-users", section: "Administration" });
