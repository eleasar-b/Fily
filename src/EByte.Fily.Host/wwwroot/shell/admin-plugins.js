// Administration > Plug-ins: every installed plug-in as a card, with its state on every instance.
// An administrator unloads, loads and reloads feature plug-ins; the change applies to every instance.
// The shell loads this module for administrators only; the API checks again.

import { icons, pageStyles, element, icon, iconButton, disabledButton, collapsible, stateOf, stateBadge, segmentLabel } from "./admin-plugins-parts.js";
import { showDetails, confirmUnload } from "./admin-plugin-details.js";
import { rolesView, isProblem } from "./admin-roles.js";

class AdminPlugins extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles, pageStyles];
      this._view = "plugins";
      this._show = "all";
      this._showRoles = "all";
      // The search links here with ?q= to show one plug-in.
      this._query = new URLSearchParams(location.search).get("q") ?? "";
      this._errors = new Map();
      this._closed = new Set();
      this._detailsClosed = new Set(["Technical details"]);
      this._load();
    }
    // Ctrl+F goes to the filter; pressed again while there, the browser's own find opens.
    this._onKey = e => {
      const filter = this.shadowRoot.querySelector(".filter input");
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "f" && filter && this.shadowRoot.activeElement !== filter && !this.shadowRoot.querySelector("dialog[open]")) {
        e.preventDefault();
        filter.focus();
        filter.select();
      }
    };
    addEventListener("keydown", this._onKey);
  }

  disconnectedCallback() {
    clearTimeout(this._timer);
    removeEventListener("keydown", this._onKey);
  }

  // The shell sets this on every navigation, also when a search result opens this page while it is shown.
  set route(_) {
    const query = new URLSearchParams(location.search).get("q");
    if (this.shadowRoot && query !== null) {
      this._query = query;
      this._view = "plugins";
      this._show = "all";
      if (this._plugins) {
        this._render();
      }
    }
  }

  async _load() {
    clearTimeout(this._timer);
    // Drawing the page anew would close an open dialog; look again once it is closed.
    if (this.shadowRoot.querySelector("dialog[open]")) {
      this._timer = setTimeout(() => this._load(), 2000);
      return;
    }
    const [response, rolesResponse] = await Promise.all([
      fetch("/api/admin/plugins").catch(() => null),
      fetch("/api/admin/plugins/roles").catch(() => null),
    ]);
    if (!response?.ok || !rolesResponse?.ok) {
      this._loadError = `Fily could not load the plug-ins (${(response?.ok ? rolesResponse : response)?.status ?? "no connection"}).`;
    } else {
      this._loadError = null;
      this._plugins = await response.json();
      this._roles = await rolesResponse.json();
    }
    this._render();
    // While a change is on its way to the instances, look again soon.
    const busy = !this._loadError && this._plugins.some(p => stateOf(p).busy);
    if (this.isConnected && (this._loadError || busy)) {
      this._timer = setTimeout(() => this._load(), 2000);
    }
    // Once it has arrived, the navigation shows the apps of the plug-ins that run now.
    const changed = this._plugins?.find(p => p.id === this._changedId);
    if (changed && !this._loadError && !stateOf(changed).busy) {
      this._changedId = null;
      dispatchEvent(new Event("fily:apps-changed"));
    }
  }

  async change(plugin, action) {
    this._changedId = plugin.id;
    this._errors.delete(plugin.id);
    const response = await fetch(`/api/admin/plugins/${plugin.id}/${action}`, { method: "POST" }).catch(() => null);
    if (!response?.ok) {
      const problem = await response?.json().catch(() => null);
      this._errors.set(plugin.id, problem?.detail ?? `The plug-in could not be changed (${response?.status ?? "no connection"}).`);
    }
    await this._load();
  }

  // Only asked when dependents go too; a plain unload can be undone with Load.
  act(plugin, action) {
    if (action === "unload" && plugin.dependents.length > 0) {
      confirmUnload(this, plugin);
    } else {
      this.change(plugin, action);
    }
  }

  // Opens the Roles view filtered to one role, as the details dialog links to it.
  showRole(key) {
    this._view = "roles";
    this._showRoles = "all";
    this._query = key;
    this._render();
  }

  openDetails(key) {
    const plugin = this._plugins?.find(p => p.key === key);
    if (plugin) {
      showDetails(this, plugin);
    }
  }

  // Why an action is not possible now, or null when it is.
  actionBlocked(plugin, state, action) {
    if (plugin.lockedBy) {
      return `Disabled by the deployment (${plugin.lockedBy}), so it cannot be loaded here.`;
    }
    if (plugin.inactiveReason) {
      return plugin.inactiveReason;
    }
    if (plugin.stage === "Infrastructure") {
      return "Infrastructure plug-in: always loaded, cannot be unloaded or reloaded here.";
    }
    if (state.busy) {
      return `${state.text}. ${state.detail}`;
    }
    if (action === "load" && plugin.blockedBy.length > 0) {
      return `Needs ${plugin.blockedBy.map(b => b.name).join(", ")}. Load ${plugin.blockedBy.length === 1 ? "it" : "them"} first.`;
    }
    return action === "unload" ? plugin.unloadBlockedReason : null;
  }

  _actions(plugin, state) {
    if (plugin.lockedBy || plugin.inactiveReason) {
      return [disabledButton("Load", icon(icons.ban), this.actionBlocked(plugin, state, "load"), "power-locked")];
    }
    if (plugin.stage === "Infrastructure") {
      return [disabledButton("Unload", icon(icons.lock), this.actionBlocked(plugin, state, "unload"))];
    }
    if (state.busy) {
      return [
        disabledButton("Working", element("span", { className: "fy-spin" }), `${state.text}. ${state.detail}`),
        element("button", { className: `fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon ${plugin.loaded ? "power-on" : "power-off"}`, ariaLabel: "Unload", disabled: true }, icon(icons.power)),
      ];
    }
    const action = plugin.loaded ? "unload" : "load";
    // A plug-in that should run but failed is not running: red, like an unloaded one.
    const power = plugin.loaded && state.badge !== "danger" ? "power-on" : "power-off";
    const blocked = this.actionBlocked(plugin, state, action);
    return [
      plugin.loaded ? iconButton("Reload", icons.reload, () => this.change(plugin, "reload")) : null,
      blocked
        ? disabledButton(plugin.loaded ? "Unload" : "Load", icon(icons.power), blocked, power)
        : iconButton(plugin.loaded ? "Unload" : "Load", icons.power, () => this.act(plugin, action), power),
    ].filter(Boolean);
  }

  _card(plugin) {
    const state = stateOf(plugin);
    const meta = [plugin.version, plugin.authors].filter(Boolean);
    const error = this._errors.get(plugin.id);
    return element("article", { className: "fy-panel", ariaLabel: plugin.name, style: "display: flex; flex-direction: column" },
      element("div", { className: "fy-stack", style: "gap: 8px; padding: 16px; flex: 1" },
        element("div", { className: "fy-row", style: "gap: 8px; flex-wrap: nowrap; align-items: flex-start" },
          element("h2", { className: "card-title", title: plugin.key, textContent: plugin.name }), stateBadge(state)),
        meta.length > 0 ? element("div", { className: "fy-row", style: "gap: 6px; font-size: 12px; line-height: 16px; color: var(--ink-muted)", textContent: meta.join(" · ") }) : null,
        plugin.description ? element("p", { className: "fy-help card-text", title: plugin.description, textContent: plugin.description }) : null,
        error ? element("p", { className: "fy-help", style: "margin: 0; color: var(--danger)", role: "alert", textContent: error }) : null),
      element("div", { className: "card-foot" },
        element("span", { className: "fy-row", style: "gap: 8px" },
          element("button", { className: "fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon", title: "Details", ariaLabel: `Details of ${plugin.name}`, onclick: () => showDetails(this, plugin) }, icon(icons.info)),
          plugin.settingsSection && plugin.loaded ? element("a", { className: "fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon", href: `/admin/settings?section=${encodeURIComponent(plugin.settingsSection)}`, title: "Settings", ariaLabel: "Settings" }, icon(icons.settings)) : null),
        element("span", { className: "fy-row", style: "gap: 8px; margin-left: auto" }, ...this._actions(plugin, state))));
  }

  _group(title, plugins) {
    return plugins.length === 0 ? null : collapsible(title, this._closed, element("div", { className: "fy-cards" }, ...plugins.map(p => this._card(p))));
  }

  _pluginsView() {
    const plugins = this._plugins ?? [];
    const filters = {
      all: () => true,
      loaded: p => stateOf(p).loaded,
      unloaded: p => !stateOf(p).loaded && !stateOf(p).busy && !stateOf(p).problem && !stateOf(p).disabled,
      disabled: p => stateOf(p).disabled,
      problems: p => stateOf(p).problem,
    };
    const query = this._query.trim().toLowerCase();
    // A whole key (as the search links with) shows only that plug-in, not others whose key contains it.
    const exact = plugins.some(p => p.key.toLowerCase() === query);
    const shown = plugins.filter(filters[this._show])
      .filter(p => query === "" || (exact ? p.key.toLowerCase() === query : [p.name, p.key, p.authors].some(text => text?.toLowerCase().includes(query))));
    const segment = (key, label) => element("button", {
      ariaPressed: String(this._show === key),
      onclick: () => { this._show = key; this._render(); },
    }, segmentLabel(`${label} ${plugins.filter(filters[key]).length}`));
    return {
      segments: [segment("all", "All"), segment("loaded", "Loaded"), segment("unloaded", "Unloaded"), segment("disabled", "Disabled"), segment("problems", "Problems")],
      placeholder: "Filter plug-ins",
      content: [
        this._plugins && shown.length === 0 ? element("p", { className: "fy-help", textContent: "No plug-in matches." }) : null,
        this._group("Feature plug-ins", shown.filter(p => p.stage === "Feature")),
        this._group("Infrastructure plug-ins", shown.filter(p => p.stage === "Infrastructure")),
      ],
    };
  }

  _rolesView() {
    const roles = this._roles ?? [];
    const segment = (key, label, count) => element("button", {
      ariaPressed: String(this._showRoles === key),
      onclick: () => { this._showRoles = key; this._render(); },
    }, segmentLabel(`${label} ${count}`));
    return {
      segments: [segment("all", "All", roles.length), segment("problems", "Problems", roles.filter(isProblem).length)],
      placeholder: "Filter by role or plug-in",
      content: this._roles ? rolesView(this, roles, this._showRoles, this._query) : [],
    };
  }

  _render() {
    const view = this._view === "roles" ? this._rolesView() : this._pluginsView();
    const filterInput = element("input", { className: "fy-input", placeholder: view.placeholder, ariaLabel: view.placeholder, value: this._query });
    filterInput.addEventListener("input", () => {
      this._query = filterInput.value;
      this._render();
    });
    const viewButton = (key, label, path) => element("button", {
      ariaPressed: String(this._view === key),
      style: "display: inline-flex; align-items: center; gap: 6px",
      onclick: () => { this._view = key; this._render(); },
    }, icon(path, "width: 14px; height: 14px"), segmentLabel(label));

    const typing = this.shadowRoot.activeElement?.localName === "input";
    this.shadowRoot.replaceChildren(element("div", { className: "fy fy-stack" },
      element("div", { className: "fy-shell__bar", style: "flex-wrap: wrap; justify-content: space-between" },
        element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "Plug-ins" }),
        Object.assign(element("div", { className: "fy-seg", role: "group" }, viewButton("plugins", "Plug-ins", icons.grid), viewButton("roles", "Roles", icons.roles)), { ariaLabel: "View" })),
      element("div", { className: "fy-row", style: "justify-content: space-between; gap: 12px; flex-wrap: wrap" },
        Object.assign(element("div", { className: "fy-seg", role: "group" }, ...view.segments), { ariaLabel: "Show" }),
        element("label", { className: "filter" }, icon(icons.filter), filterInput, element("span", {}, element("kbd", { textContent: "Ctrl" }), element("kbd", { textContent: "F" })))),
      this._loadError ? element("p", { className: "fy-help", style: "margin: 0; color: var(--danger)", role: "alert", textContent: this._loadError }) : null,
      ...view.content));
    // The page is drawn anew; keep typing in the new field.
    if (typing) {
      filterInput.focus();
      filterInput.setSelectionRange(filterInput.value.length, filterInput.value.length);
    }
  }
}

customElements.define("fily-admin-plugins", AdminPlugins);
window.fily.registerNavigation({ path: "/admin/plugins", label: "Plug-ins", icon: icons.plug, element: "fily-admin-plugins", section: "Administration" });
