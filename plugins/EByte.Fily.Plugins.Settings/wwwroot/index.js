// Administration > Settings: the settings that plug-ins declare, one panel per section. Each panel
// is saved on its own, all or nothing. Values the deployment sets are shown locked, with what sets
// them. Only administrators see the page; the API checks again.

const icons = {
  settings: "M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12M20 18h0M14 4v4M8 10v4M16 16v4",
  lock: "M7 11V8a5 5 0 0 1 10 0v3M5 11h14v10H5z",
  reset: "M3 12a9 9 0 1 0 3-6.7M3 4v5h5",
};
const masked = "••••••••••••";

function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null && child !== undefined));
  return node;
}

function icon(path, style = "") {
  const span = element("span");
  span.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true" style="${style}"><path d="${path}"/></svg>`;
  return span.firstChild;
}

// "Set by <code>Fily__Mail__Host</code>."
function setBy(name) {
  return element("div", { className: "fy-help", style: "margin: 0" }, "Set by ", element("code", { textContent: name }), ".");
}

const rowStyle = "display: grid; grid-template-columns: 1fr 280px; gap: 24px; padding: 16px; border-bottom: 1px solid var(--border)";

class SettingsPage extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles];
      void this._load();
    }
  }

  async _load() {
    try {
      this._render(await window.fily.request("/api/ebyte.fily.settings"));
    } catch (error) {
      this.shadowRoot.replaceChildren(element("p", { className: "fy-help", role: "alert", textContent: error.message }));
    }
  }

  _render(sections) {
    const panels = sections.map(section => this._panel(section));
    const links = panels.map(panel => element("a", {
      href: `#${panel.id}`,
      textContent: panel.section.title,
      onclick: e => {
        e.preventDefault();
        e.stopPropagation();
        for (const link of links) {
          link.removeAttribute("aria-current");
        }
        e.currentTarget.setAttribute("aria-current", "location");
        this.shadowRoot.getElementById(panel.id)?.scrollIntoView({ behavior: "smooth", block: "start" });
      },
    }));

    // The Plug-ins page links here with ?section= to open the plug-in's own section.
    const wanted = new URLSearchParams(location.search).get("section")?.toLowerCase();
    const start = Math.max(0, panels.findIndex(panel => panel.section.section.toLowerCase() === wanted));
    links[start]?.setAttribute("aria-current", "location");
    this.shadowRoot.replaceChildren(element("div", { className: "fy fy-stack" },
      element("div", { className: "fy-shell__bar", style: "flex-wrap: wrap" },
        element("div", {},
          element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "Settings" }),
          element("p", { className: "fy-help", style: "margin: 4px 0 0", textContent: "Each section is saved on its own and applies to every instance of this installation. Settings your deployment sets are locked here." }))),
      sections.length === 0
        ? element("p", { className: "fy-help", textContent: "No plug-in has settings." })
        : sections.length === 1
          ? element("div", { style: "max-width: 960px" }, panels[0].element)
          : element("div", { style: "display: grid; grid-template-columns: 200px minmax(0, 960px); gap: 24px; align-items: start" },
            Object.assign(element("nav", { className: "fy-subnav" }, ...links), { ariaLabel: "Sections" }),
            element("div", { className: "fy-stack", style: "gap: 24px; min-width: 0" }, ...panels.map(panel => panel.element)))));
    if (start > 0) {
      panels[start].element.scrollIntoView({ block: "start" });
    }
  }

  // A panel that, after saving or discarding, replaces itself with a fresh one and leaves the other panels' changes alone.
  _panel(section) {
    const panel = new SectionPanel(section, async fetchAgain => {
      let fresh = section;
      if (fetchAgain) {
        const sections = await window.fily.request("/api/ebyte.fily.settings").catch(() => []);
        fresh = sections.find(s => s.section === section.section) ?? section;
      }
      panel.element.replaceWith(this._panel(fresh).element);
    });
    return panel;
  }
}

// One section: its fields, the changes not saved yet, and saving them.
class SectionPanel {
  constructor(section, replace) {
    this.section = section;
    this.id = "section-" + section.section.replaceAll(":", "-").toLowerCase();
    this._replace = replace;
    this._changes = new Map();
    this._problems = [];
    this._saving = false;
    this._acting = false;
    this._rows = section.settings.map(field => this._row(field));
    this._buttons = element("span", { className: "fy-row", style: "gap: 8px" });
    this._alert = element("div", { className: "fy-help", role: "alert", style: "color: var(--danger); padding: 0 16px" });
    const titleId = this.id + "-title";
    this.element = element("section", { className: "fy-panel", id: this.id },
      element("div", { className: "fy-panel__head" },
        element("span", { className: "fy-row", style: "gap: 8px" },
          element("span", { id: titleId, textContent: section.title }),
          element("span", { className: "fy-badge fy-badge--neutral", textContent: section.pluginKey === "Fily" ? "Fily core" : section.stage })),
        this._buttons),
      this._alert,
      element("div", { style: "display: flex; flex-direction: column" }, ...this._rows.map(row => row.element)));
    this.element.setAttribute("aria-labelledby", titleId);
    this._update();
  }

  // The value a field has once the changes are saved; a reset counts as its default.
  _valueOf(key) {
    const field = this.section.settings.find(f => f.key.toLowerCase() === key.toLowerCase());
    if (this._changes.has(field?.key)) {
      return this._changes.get(field.key) ?? field.defaultValue;
    }
    return field?.value ?? null;
  }

  _row(field) {
    const id = `${this.id}-${field.key.split(":").at(-1).toLowerCase()}`;
    const left = element("div", { className: "fy-stack", style: "gap: 4px" },
      element("label", { className: "fy-label", htmlFor: id, textContent: field.title }),
      field.description ? element("span", { className: "fy-help", textContent: field.description }) : null);
    const row = { field, error: element("span", { className: "fy-help", id: `${id}-error`, style: "color: var(--danger)" }), element: element("div", { style: rowStyle }, left) };
    const lockedBy = field.lockedBy ?? (field.isBootstrap ? field.environmentVariable : null);

    if (lockedBy !== null) {
      if (field.type === "Boolean") {
        const toggle = element("input", { id, type: "checkbox", className: "fy-toggle", checked: field.value === "true", disabled: true });
        row.element.append(element("div", { className: "fy-stack", style: "gap: 4px; align-items: flex-end" }, toggle, setBy(lockedBy)));
        return row;
      }

      const shown = field.isSecret ? (field.isSet ? masked : "") : field.value ?? "";
      const input = element("input", {
        id, className: "fy-input fy-input--mono", value: shown, placeholder: "Not set", disabled: true,
        style: "background: var(--surface-50); color: var(--ink-muted); padding-right: 36px",
      });
      row.element.append(element("div", { className: "fy-stack", style: "gap: 4px" },
        element("div", { style: "position: relative" }, input, icon(icons.lock, "position: absolute; right: 10px; top: 9px; color: var(--ink-muted)")),
        setBy(lockedBy)));
      return row;
    }

    const change = value => {
      // A field that is edited again drops its old problems.
      this._problems = this._problems.filter(p => !p.keys.some(k => k.toLowerCase() === field.key.toLowerCase()));
      if (value === (field.isSecret ? "" : field.value ?? "")) {
        this._changes.delete(field.key);
      } else {
        this._changes.set(field.key, value);
      }
      this._update();
    };

    if (field.type === "Boolean") {
      row.input = element("input", { id, type: "checkbox", className: "fy-toggle", checked: field.value === "true", onchange: e => change(String(e.target.checked)) });
      row.element.append(element("div", { className: "fy-stack", style: "gap: 4px; align-items: flex-end" }, row.input, row.error));
      return row;
    }

    if (field.type === "Choice") {
      row.input = element("select", { id, className: "fy-input", style: "flex: 1; min-width: 0", onchange: e => change(e.target.value) },
        ...field.choices.map(choice => element("option", { value: choice, textContent: choice, selected: choice === field.value })));
    } else {
      row.input = element("input", {
        id,
        className: "fy-input",
        style: "flex: 1; min-width: 0",
        type: field.isSecret ? "password" : "text",
        value: field.isSecret ? "" : field.value ?? "",
        placeholder: field.isSecret ? (field.isSet ? masked : "Not set") : "",
        autocomplete: field.isSecret ? "new-password" : "off",
        inputMode: field.type === "WholeNumber" ? "numeric" : field.type === "Number" ? "decimal" : "text",
        oninput: e => change(e.target.value),
      });
    }

    const controls = element("div", { className: "fy-row", style: "gap: 8px" }, row.input);
    if (field.source === "Ui") {
      const label = `Reset to default (${field.isSecret ? "not set" : field.defaultValue || "empty"})`;
      controls.append(element("button", {
        type: "button", className: "fy-btn fy-btn--secondary", title: label, style: "padding: 0 10px",
        onclick: () => {
          row.input.value = field.isSecret ? "" : field.defaultValue ?? "";
          this._changes.set(field.key, null);
          this._update();
        },
      }, icon(icons.reset)));
      controls.lastChild.setAttribute("aria-label", label);
    }
    row.element.append(element("div", { className: "fy-stack", style: "gap: 4px" }, controls, row.error));
    return row;
  }

  // Shows what changed, which fields apply, and the buttons that fit.
  _update() {
    let lastVisible = null;
    for (const row of this._rows) {
      const condition = row.field.visibleWhen;
      const visible = !condition || String(this._valueOf(condition.key)).toLowerCase() === condition.value.toLowerCase();
      // Not the hidden attribute: the row's display: grid would win over it.
      row.element.style.display = visible ? "grid" : "none";
      row.element.style.borderBottom = "1px solid var(--border)";
      lastVisible = visible ? row : lastVisible;

      const changed = this._changes.has(row.field.key);
      row.element.style.background = changed ? "var(--primary-subtle)" : "";
    }
    if (lastVisible) {
      lastVisible.element.style.borderBottom = "";
    }

    // A problem goes under the fields it is about, if they are shown; the rest goes to the top of the panel.
    const shown = new Set();
    for (const row of this._rows) {
      const messages = row.element.style.display === "none" || !row.input
        ? []
        : this._problems.filter(p => p.keys.some(k => k.toLowerCase() === row.field.key.toLowerCase()));
      messages.forEach(p => shown.add(p));
      row.error.textContent = messages.map(p => p.message).join(" ");
      if (row.input) {
        row.input.style.borderColor = messages.length > 0 ? "var(--danger)" : "";
        row.input.toggleAttribute("aria-invalid", messages.length > 0);
        if (messages.length > 0) {
          row.input.setAttribute("aria-describedby", row.error.id);
        } else {
          row.input.removeAttribute("aria-describedby");
        }
      }
    }
    this._alert.replaceChildren(...this._problems.filter(p => !shown.has(p)).map(p => element("p", { style: "margin: 8px 0", textContent: p.message })));
    if (this._saving) {
      const button = element("button", { className: "fy-btn fy-btn--secondary fy-btn--sm", disabled: true, style: "gap: 6px" },
        element("span", { className: "fy-spin" }), element("span", { role: "status", textContent: "Saving" }));
      button.setAttribute("aria-busy", "true");
      this._buttons.replaceChildren(button);
      return;
    }

    const dirty = this._changes.size > 0;
    const hasEditable = this.section.settings.some(f => f.lockedBy === null && !f.isBootstrap);
    this._buttons.replaceChildren(...[
      this.section.action ? this._actionButton(dirty) : null,
      dirty ? element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm", textContent: "Discard", onclick: () => this._replace(false) }) : null,
      hasEditable ? element("button", {
        className: `fy-btn ${dirty ? "fy-btn--primary" : "fy-btn--secondary"} fy-btn--sm`,
        textContent: "Save",
        disabled: !dirty,
        onclick: () => this._confirmAndSave(),
      }) : null].filter(button => button !== null));
  }

  // The section's own button, such as "Send test mail"; it works with the saved values.
  _actionButton(dirty) {
    const button = element("button", {
      className: "fy-btn fy-btn--secondary fy-btn--sm",
      style: "gap: 6px",
      disabled: dirty || this._acting,
      title: dirty ? "Save or discard your changes first" : "",
      onclick: () => this._act(),
    }, this._acting ? element("span", { className: "fy-spin" }) : null, this.section.action.title);
    button.setAttribute("aria-busy", String(this._acting));
    return button;
  }

  async _act() {
    this._acting = true;
    this._update();
    try {
      const { message } = await window.fily.request(this.section.action.path, { method: "POST" });
      window.fily.toast(message);
    } catch (error) {
      window.fily.toast(error.message, { kind: "error" });
    }
    this._acting = false;
    this._update();
  }

  // A change to a setting read only at start reloads the plug-in on every instance: ask first.
  _confirmAndSave() {
    const restarting = this.section.settings.filter(f => f.requiresRestart && this._changes.has(f.key));
    if (restarting.length === 0) {
      void this._save();
      return;
    }

    const dialog = element("dialog", { className: "fy fy-dialog", style: "padding: 0", onclose: () => dialog.remove() },
      element("div", { className: "fy-dialog__head" }, element("h2", { className: "fy-dialog__title", id: `${this.id}-restart`, textContent: "Reload needed" })),
      element("div", { className: "fy-dialog__body" },
        element("p", { style: "margin: 0", textContent: "Some of these settings apply only after a reload. Saving reloads this part of Fily on every instance." })),
      element("div", { className: "fy-dialog__foot" },
        element("button", { className: "fy-btn fy-btn--ghost", textContent: "Cancel", onclick: () => dialog.close() }),
        element("button", { className: "fy-btn fy-btn--primary", textContent: "Save and reload", onclick: () => { dialog.close(); void this._save(); } })));
    dialog.setAttribute("aria-labelledby", `${this.id}-restart`);
    this.element.append(dialog);
    dialog.showModal();
  }

  async _save() {
    this._saving = true;
    this._problems = [];
    this._update();
    // An empty secret field keeps the saved secret, so it is not sent.
    const values = Object.fromEntries([...this._changes].filter(([key, value]) => {
      return !(value === "" && this.section.settings.find(f => f.key === key)?.isSecret);
    }));
    try {
      await window.fily.request(`/api/ebyte.fily.settings/${encodeURIComponent(this.section.section)}`, { method: "PUT", body: { values } });
    } catch (error) {
      this._saving = false;
      // A rule over several settings comes once per setting: together again, editing one of them clears it under all.
      this._problems = error.errors.length > 0
        ? [...Map.groupBy(error.errors, e => e.detail)].map(([message, errors]) => ({ keys: errors.flatMap(e => e.field ?? []), message }))
        : [{ keys: [], message: error.message }];
      this._update();
      return;
    }
    this._replace(true);
  }
}

customElements.define("fily-settings", SettingsPage);
if (window.fily.user.isAdmin) {
  window.fily.registerNavigation({ path: "/admin/settings", label: "Settings", icon: icons.settings, element: "fily-settings", section: "Administration" });
}
