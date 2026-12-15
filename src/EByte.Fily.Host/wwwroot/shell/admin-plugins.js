// Administration > Plug-ins: every installed plug-in as a card, with its state on every instance.
// An administrator unloads, loads and reloads feature plug-ins; the change applies to every instance.
// The shell loads this module for administrators only; the API checks again.

const icons = {
  plug: "M9 3v4M15 3v4M7 7h10v4a5 5 0 0 1-10 0zM12 16v5",
  settings: "M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12M14 4v4M8 10v4M16 16v4",
  reload: "M20 12a8 8 0 1 1-2.3-5.7M20 4v5h-5",
  power: "M12 3v8M6.3 6.3a8 8 0 1 0 11.4 0",
  lock: "M7 11V8a5 5 0 0 1 10 0v3M5 11h14v10H5z",
  ban: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM5.6 5.6l12.8 12.8",
  info: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 11v5M12 8h0",
  chevron: "M6 9l6 6 6-6",
};

const pageStyles = new CSSStyleSheet();
pageStyles.replaceSync(`
  .fy-cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 16px; }
  summary { display: flex; align-items: center; gap: 6px; cursor: pointer; list-style: none; font-size: 13px; line-height: 18px; font-weight: 600; color: var(--ink-muted); }
  summary::-webkit-details-marker { display: none; }
  .fy-chev { transition: transform .15s; }
  details:not([open]) .fy-chev { transform: rotate(-90deg); }
  .card-title { margin: 0; font-size: 15px; line-height: 20px; font-weight: 600; flex: 1; min-width: 0; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .card-text { margin: 0; color: var(--ink); display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
  .card-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 10px 16px; border-top: 1px solid var(--border); background: var(--surface-50); min-height: 49px; }
  .card-foot .fy-btn--icon { width: 28px; }
  .card-foot .fy-icon { width: 16px; height: 16px; }
  /* The power button shows the state: running, stopped, or switched off by the deployment. */
  .card-foot .power-on { color: var(--primary); border-color: var(--primary); }
  .card-foot .power-off { color: var(--danger); border-color: var(--danger); }
  .card-foot .power-locked { color: var(--warning); border-color: var(--warning); }
`);

function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null && child !== undefined && child !== false));
  return node;
}

function icon(path, style = "") {
  const span = element("span");
  span.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true" style="${style}"><path d="${path}"/></svg>`;
  return span.firstChild;
}

function iconButton(label, path, onclick, extraClass = "") {
  return element("button", { className: `fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon ${extraClass}`, title: label, ariaLabel: label, onclick }, icon(path));
}

// A disabled button gets no mouse events, so its tooltip sits on a wrapper that keyboard users reach too.
function disabledButton(label, content, reason, extraClass = "") {
  const button = element("button", { className: `fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon ${extraClass}`, ariaLabel: `${label}: ${reason}`, disabled: true }, content);
  return element("span", { style: "display: inline-flex", tabIndex: 0, title: reason }, button);
}

function chevron() {
  const svg = icon(icons.chevron, "width: 16px; height: 16px");
  svg.classList.add("fy-chev");
  return svg;
}

function plural(count, word) {
  return `${count} ${word}${count === 1 ? "" : "s"}`;
}

// What the card shows about the plug-in on all instances together.
function stateOf(plugin) {
  const instances = plugin.instances;
  const behind = plugin.stage === "Feature" ? instances.filter(i => i.generation < plugin.generation) : [];
  if (behind.length > 0) {
    const done = instances.length - behind.length;
    return { busy: true, badge: "neutral", text: plugin.loaded ? "Loading" : "Unloading", detail: `Done on ${done} of ${plural(instances.length, "instance")}.` };
  }

  const failed = instances.filter(i => i.state === "Failed");
  if (failed.length > 0) {
    const where = failed.length < instances.length ? ` (on ${failed.map(i => i.instance).join(", ")})` : "";
    return { problem: true, badge: "danger", text: "Failed", detail: `${failed[0].error ?? "The plug-in could not be loaded."}${where}` };
  }

  const leaked = instances.filter(i => i.state === "Leaked");
  if (leaked.length > 0) {
    return {
      problem: true,
      badge: "warning",
      text: "Memory not freed",
      detail: `Unloaded, but ${leaked.length} of ${plural(instances.length, "instance")} (${leaked.map(i => i.instance).join(", ")}) still ${leaked.length === 1 ? "holds" : "hold"} it in memory. Restarting ${leaked.length === 1 ? "that instance" : "them"} frees it.`,
    };
  }

  const loaded = instances.filter(i => i.state === "Loaded").length;
  if (instances.length > 0 && loaded > 0 && loaded < instances.length) {
    return { problem: true, badge: "warning", text: `Loaded on ${loaded} of ${instances.length}`, detail: `Not loaded on ${instances.filter(i => i.state !== "Loaded").map(i => i.instance).join(", ")}.` };
  }

  const isLoaded = instances.length > 0 ? loaded > 0 : plugin.loaded;
  return isLoaded ? { loaded: true, badge: "success", text: "Loaded" } : plugin.lockedBy
    ? { disabled: true, badge: "warning", text: "Disabled" }
    : { badge: "neutral", text: "Unloaded" };
}

class AdminPlugins extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles, pageStyles];
      this._show = "all";
      // The search links here with ?q= to show one plug-in.
      this._query = new URLSearchParams(location.search).get("q") ?? "";
      this._errors = new Map();
      this._closed = new Set();
      this._load();
    }
  }

  disconnectedCallback() {
    clearTimeout(this._timer);
  }

  // The shell sets this on every navigation, also when a search result opens this page while it is shown.
  set route(_) {
    const query = new URLSearchParams(location.search).get("q");
    if (this.shadowRoot && query !== null) {
      this._query = query;
      this._show = "all";
      if (this._plugins) {
        this._render();
      }
    }
  }

  async _load() {
    clearTimeout(this._timer);
    // Drawing the page anew would close an open confirmation; look again once it is answered.
    if (this.shadowRoot.querySelector("dialog[open]")) {
      this._timer = setTimeout(() => this._load(), 2000);
      return;
    }
    const response = await fetch("/api/admin/plugins").catch(() => null);
    if (!response?.ok) {
      this._loadError = `Fily could not load the plug-ins (${response?.status ?? "no connection"}).`;
    } else {
      this._loadError = null;
      this._plugins = await response.json();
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

  async _change(plugin, action) {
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
  _confirmUnload(plugin) {
    const titleId = `unload-${plugin.id}`;
    const dialog = element("dialog", { className: "fy fy-dialog", style: "padding: 0", onclose: () => dialog.remove() },
      element("div", { className: "fy-dialog__head" },
        element("h2", { className: "fy-dialog__title", id: titleId }, "Unload ", element("span", { className: "fy-truncate", textContent: plugin.name }), "?")),
      element("div", { className: "fy-dialog__body" },
        element("div", { className: "fy-stack", style: "gap: 6px" },
          element("span", { textContent: "The following dependent plug-ins will also be unloaded:" }),
          element("ul", { style: "margin: 0; padding-left: 20px; display: flex; flex-direction: column; gap: 2px" },
            ...plugin.dependents.map(d => element("li", { textContent: d.name }))))),
      element("div", { className: "fy-dialog__foot" },
        element("button", { className: "fy-btn fy-btn--secondary", textContent: "Cancel", onclick: () => dialog.close() }),
        element("button", { className: "fy-btn fy-btn--danger", textContent: "Unload", onclick: () => { dialog.close(); this._change(plugin, "unload"); } })));
    dialog.setAttribute("aria-labelledby", titleId);
    this.shadowRoot.append(dialog);
    dialog.showModal();
  }

  _actions(plugin, state) {
    if (plugin.lockedBy) {
      return [disabledButton("Load", icon(icons.ban), `Disabled by the deployment (${plugin.lockedBy}), so it cannot be loaded here.`, "power-locked")];
    }
    if (plugin.stage === "Infrastructure") {
      return [disabledButton("Unload", icon(icons.lock), "Infrastructure plug-in: always loaded, cannot be unloaded or reloaded here.")];
    }
    if (state.busy) {
      return [
        disabledButton("Working", element("span", { className: "fy-spin" }), `${state.text}. ${state.detail}`),
        element("button", { className: `fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon ${plugin.loaded ? "power-on" : "power-off"}`, ariaLabel: "Unload", disabled: true }, icon(icons.power)),
      ];
    }
    if (!plugin.loaded) {
      return [plugin.blockedBy.length > 0
        ? disabledButton("Load", icon(icons.power), `Needs ${plugin.blockedBy.map(b => b.name).join(", ")}. Load ${plugin.blockedBy.length === 1 ? "it" : "them"} first.`, "power-off")
        : iconButton("Load", icons.power, () => this._change(plugin, "load"), "power-off")];
    }
    // A plug-in that should run but failed is not running: red, like an unloaded one.
    const power = state.badge === "danger" ? "power-off" : "power-on";
    return [
      iconButton("Reload", icons.reload, () => this._change(plugin, "reload")),
      plugin.unloadBlockedReason
        ? disabledButton("Unload", icon(icons.power), plugin.unloadBlockedReason, power)
        : iconButton("Unload", icons.power, () => (plugin.dependents.length > 0 ? this._confirmUnload(plugin) : this._change(plugin, "unload")), power),
    ];
  }

  _card(plugin) {
    const state = stateOf(plugin);
    const badge = element("span", { className: `fy-badge fy-badge--${state.badge}` }, state.text);
    if (state.detail) {
      badge.title = state.detail;
      badge.tabIndex = 0;
      badge.ariaLabel = `${state.text}: ${state.detail}`;
      if (!state.busy) {
        badge.append(icon(icons.info, "width: 12px; height: 12px"));
      }
    }
    const meta = [plugin.version, plugin.authors].filter(Boolean);
    const error = this._errors.get(plugin.id);
    return element("article", { className: "fy-panel", ariaLabel: plugin.name, style: "display: flex; flex-direction: column" },
      element("div", { className: "fy-stack", style: "gap: 8px; padding: 16px; flex: 1" },
        element("div", { className: "fy-row", style: "gap: 8px; flex-wrap: nowrap; align-items: flex-start" },
          element("h2", { className: "card-title", title: plugin.key, textContent: plugin.name }), badge),
        meta.length > 0 ? element("div", { className: "fy-row", style: "gap: 6px; font-size: 12px; line-height: 16px; color: var(--ink-muted)", textContent: meta.join(" · ") }) : null,
        plugin.description ? element("p", { className: "fy-help card-text", title: plugin.description, textContent: plugin.description }) : null,
        error ? element("p", { className: "fy-help", style: "margin: 0; color: var(--danger)", role: "alert", textContent: error }) : null),
      element("div", { className: "card-foot" },
        plugin.settingsSection && plugin.loaded ? element("a", { className: "fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon", href: `/admin/settings?section=${encodeURIComponent(plugin.settingsSection)}`, title: "Settings", ariaLabel: "Settings" }, icon(icons.settings)) : null,
        element("span", { className: "fy-row", style: "gap: 8px; margin-left: auto" }, ...this._actions(plugin, state))));
  }

  _group(title, plugins) {
    if (plugins.length === 0) {
      return null;
    }
    const details = element("details", { className: "fy-stack", style: "gap: 12px", open: !this._closed.has(title) },
      element("summary", {}, chevron(), element("span", { textContent: title })),
      element("div", { className: "fy-cards" }, ...plugins.map(p => this._card(p))));
    details.addEventListener("toggle", () => {
      if (details.open) {
        this._closed.delete(title);
      } else {
        this._closed.add(title);
      }
    });
    return details;
  }

  _render() {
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
      textContent: `${label} ${plugins.filter(filters[key]).length}`,
      onclick: () => { this._show = key; this._render(); },
    });
    const filterInput = element("input", { className: "fy-input", placeholder: "Filter by name, key or author", ariaLabel: "Filter plug-ins", value: this._query });
    filterInput.addEventListener("input", () => {
      this._query = filterInput.value;
      this._render();
    });

    const typing = this.shadowRoot.activeElement?.localName === "input";
    this.shadowRoot.replaceChildren(element("div", { className: "fy fy-stack" },
      element("div", { className: "fy-shell__bar", style: "flex-wrap: wrap; align-items: flex-start" },
        element("div", {},
          element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "Plug-ins" }),
          element("p", { className: "fy-help", style: "margin: 4px 0 0", textContent: "Loading, unloading and reloading applies to every instance of this installation. New plug-ins are installed with the deployment." }))),
      element("div", { className: "fy-row", style: "justify-content: space-between; gap: 12px; flex-wrap: wrap" },
        Object.assign(element("div", { className: "fy-seg", role: "group" }, segment("all", "All"), segment("loaded", "Loaded"), segment("unloaded", "Unloaded"), segment("disabled", "Disabled"), segment("problems", "Problems")), { ariaLabel: "Show" }),
        element("label", { style: "width: 280px; max-width: 100%" }, filterInput)),
      this._loadError ? element("p", { className: "fy-help", style: "margin: 0; color: var(--danger)", role: "alert", textContent: this._loadError }) : null,
      this._plugins && shown.length === 0 ? element("p", { className: "fy-help", textContent: "No plug-in matches." }) : null,
      this._group("Feature plug-ins", shown.filter(p => p.stage === "Feature")),
      this._group("Infrastructure plug-ins", shown.filter(p => p.stage === "Infrastructure"))));
    // The page is drawn anew; keep typing in the new field.
    if (typing) {
      filterInput.focus();
      filterInput.setSelectionRange(filterInput.value.length, filterInput.value.length);
    }
  }
}

customElements.define("fily-admin-plugins", AdminPlugins);
window.fily.registerNavigation({ path: "/admin/plugins", label: "Plug-ins", icon: icons.plug, element: "fily-admin-plugins", section: "Administration" });
