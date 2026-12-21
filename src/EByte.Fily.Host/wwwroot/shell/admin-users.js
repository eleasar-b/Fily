// Administration > Users and quotas: every account with its groups, storage and status. An
// administrator sets an account's own quota or disables it. The shell loads this module for
// administrators only; the API checks again.

const GB = 1024 ** 3;
const shield = "M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z";

function formatSize(bytes) {
  const units = ["B", "KB", "MB", "GB", "TB"];
  let unit = 0;
  while (bytes >= 1024 && unit < units.length - 1) {
    bytes /= 1024;
    unit++;
  }
  return `${unit === 0 ? bytes : bytes.toFixed(1)} ${units[unit]}`;
}

function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null));
  return node;
}

class AdminUsers extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles];
      this._load();
    }
  }

  async _request(path, init) {
    const response = await fetch(path, init);
    if (!response.ok) {
      const problem = await response.json().catch(() => null);
      throw new Error(problem?.detail ?? `${response.status} ${response.statusText}`);
    }
    return response.json();
  }

  async _load() {
    try {
      // Replaced by the Users and groups page; until then it shows the first 200 accounts.
      const [summary, page] = await Promise.all([this._request("/api/admin/users/summary"), this._request("/api/admin/users?limit=200")]);
      this._list = { defaultQuotaBytes: summary.defaultQuotaBytes, users: page.users };
      this._error = null;
    } catch (error) {
      this._error = error.message;
    }
    this._render();
  }

  async _save(user, form) {
    const gigabytes = form.elements.quota.value.trim();
    try {
      let updated = await this._request(`/api/admin/users/${user.id}/quota`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify(gigabytes === "" ? { kind: "Default" } : { kind: "Custom", bytes: Math.round(Number(gigabytes) * GB) }),
      });
      if (form.elements.disabled.checked !== user.isDisabled) {
        updated = await this._request(`/api/admin/users/${user.id}/${form.elements.disabled.checked ? "disable" : "enable"}`, { method: "POST" });
      }
      this._list.users = this._list.users.map(u => u.id === updated.id ? updated : u);
      this._editing = null;
      this._error = null;
    } catch (error) {
      this._error = error.message;
    }
    this._render();
  }

  _render() {
    const list = this._list ?? { defaultQuotaBytes: null, users: [] };
    const defaultQuota = list.defaultQuotaBytes === null ? "no limit" : formatSize(list.defaultQuotaBytes);
    const rows = list.users.map(user => {
      const quota = user.quotaBytes;
      const percent = quota ? Math.min(100, Math.round(user.storage.totalBytes / quota * 100)) : 0;
      const nearQuota = quota !== null && percent >= 90;
      const status = user.isDisabled
        ? element("span", { className: "fy-badge fy-badge--neutral", textContent: "Disabled" })
        : nearQuota
          ? element("span", { className: "fy-badge fy-badge--warning", textContent: "Near quota" })
          : element("span", { className: "fy-badge fy-badge--success", textContent: "Active" });
      const bar = element("div", { className: "fy-upload__bar" }, element("i"));
      bar.setAttribute("role", "progressbar");
      bar.setAttribute("aria-label", `Storage of ${user.name}`);
      bar.setAttribute("aria-valuemin", "0");
      bar.setAttribute("aria-valuemax", "100");
      bar.setAttribute("aria-valuenow", String(percent));
      bar.style.marginBottom = "4px";
      bar.firstChild.style.width = `${percent}%`;
      bar.firstChild.style.background = nearQuota ? "var(--warning)" : "var(--primary)";

      const row = element("tr", {},
        element("td", { style: "width: 100%" },
          element("div", {},
            element("span", { style: "font-weight: 600", textContent: user.name }),
            user.isAdmin ? element("span", { className: "fy-badge fy-badge--neutral", style: "margin-left: var(--space-2)", textContent: "Admin" }) : null),
          element("div", { className: "fy-help", textContent: user.email ?? "" })),
        element("td", { textContent: user.groups.length > 0 ? user.groups.join(", ") : "—" }),
        element("td", { style: "min-width: 200px" }, bar,
          `${formatSize(user.storage.totalBytes)} of ${quota === null ? "no limit" : formatSize(quota)}${user.quota === "Default" ? " (default)" : ""}`),
        element("td", {}, status),
        element("td", {}, element("button", {
          className: "fy-btn fy-btn--ghost fy-btn--sm",
          textContent: "Edit",
          onclick: () => { this._editing = user.id; this._render(); },
        })));
      if (this._editing !== user.id) {
        return [row];
      }

      const form = element("form", { className: "fy-row", onsubmit: e => { e.preventDefault(); this._save(user, form); } },
        element("label", { className: "fy-label", htmlFor: "quota", textContent: "Quota in GB" }),
        element("input", {
          className: "fy-input", id: "quota", name: "quota", type: "number", min: "0", step: "any", style: "width: 200px",
          placeholder: `Default (${defaultQuota})`, value: user.quota !== "Custom" ? "" : String(user.quotaBytes / GB),
        }),
        element("label", { className: "fy-row" },
          element("input", { type: "checkbox", name: "disabled", checked: user.isDisabled, disabled: user.id === window.fily.user.id }),
          "Disabled"),
        element("button", { className: "fy-btn fy-btn--primary fy-btn--sm", textContent: "Save" }),
        element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm", type: "button", textContent: "Cancel", onclick: () => { this._editing = null; this._render(); } }));
      return [row, element("tr", {}, Object.assign(element("td", {}, form), { colSpan: 5 }))];
    });

    this.shadowRoot.replaceChildren(element("div", { className: "fy fy-stack" },
      element("div", { className: "fy-shell__bar" },
        element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "Users and quotas" }),
        element("span", { className: "fy-muted", textContent: `Default quota: ${defaultQuota}` })),
      element("p", { className: "fy-help", style: "margin: 0", textContent: "People appear here after their first sign-in through your identity provider. Groups come from it at each sign-in." }),
      this._error ? element("p", { className: "fy-help", style: "color: var(--danger)", role: "alert", textContent: this._error }) : null,
      element("div", { style: "overflow-x: auto" }, element("table", { className: "fy-files" },
        element("thead", {}, element("tr", {}, ...["User", "Groups", "Storage", "Status", ""].map(text => element("th", { textContent: text })))),
        element("tbody", {}, ...rows.flat())))));
  }
}

customElements.define("fily-admin-users", AdminUsers);
window.fily.registerNavigation({ path: "/admin/users", label: "Users and quotas", icon: shield, element: "fily-admin-users", section: "Administration" });
