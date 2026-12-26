import { LitElement, html } from "lit";
import { getAccess, removeAccess, searchDirectory, setAccess } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

const levels = ["Read", "Write", "Share", "Manage"];

/**
 * The manage-access dialog: who has access to a folder or file, adding people and groups, changing
 * and removing their access. Grants from folders above are shown but changed on their folder.
 * Open it with show(node).
 */
class AccessDialog extends LitElement {
  static properties = {
    _node: { state: true },
    _access: { state: true },
    _matches: { state: true },
    _error: { state: true },
  };

  constructor() {
    super();
    this._matches = [];
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  async show(node) {
    [this._node, this._access, this._matches, this._error] = [node, null, [], null];
    await this.updateComplete;
    this.renderRoot.querySelector("dialog").showModal();
    await this._run(() => getAccess(node.id));
  }

  async _run(action) {
    try {
      this._access = await action();
      this._error = null;
    } catch (error) {
      this._error = error.message;
    }
  }

  async _search(e) {
    const input = e.target;
    const query = input.value.trim();
    const matches = query.length < 2 ? [] : await searchDirectory(query).catch(() => []);
    // An older answer must not replace a newer one.
    if (input.value.trim() === query) {
      this._matches = matches;
    }
  }

  async _add(match) {
    const level = this.renderRoot.querySelector("select[name=level]").value;
    await this._run(() => setAccess(this._node.id, match.kind, match.id, level));
    this.renderRoot.querySelector("input[name=principal]").value = "";
    this._matches = [];
  }

  _entry(entry, isOwner) {
    const fixed = isOwner || entry.inheritedFromId;
    const initials = entry.name.split(/\s+/).map(part => part[0]).join("").slice(0, 2).toUpperCase();
    const detail = isOwner ? `Owner${entry.email ? ` · ${entry.email}` : ""}` : entry.principalKind === "Group" ? "Group" : entry.email ?? "";
    return html`
      <div style="display: flex; align-items: center; gap: var(--space-3); padding: var(--space-2) 0; ${isOwner ? "" : "border-top: 1px solid var(--border)"}">
        <span class="fy-avatar" aria-hidden="true">${initials}</span>
        <span style="flex: 1; min-width: 0">
          <span style="font-weight: 600">${entry.name}</span>
          ${entry.inheritedFromId ? html`<span class="fy-badge fy-badge--neutral">From “${entry.inheritedFromName}”</span>` : null}
          <br><span class="fy-help">${detail}</span>
        </span>
        <select class="fy-input" style="width: 120px" aria-label="Access for ${entry.name}" ?disabled=${fixed}
          @change=${e => this._run(() => setAccess(this._node.id, entry.principalKind, entry.principalId, e.target.value))}>
          ${levels.map(level => html`<option ?selected=${level === entry.accessLevel}>${level}</option>`)}
        </select>
        <button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Remove ${entry.name}" ?disabled=${fixed}
          @click=${() => this._run(() => removeAccess(this._node.id, entry.principalKind, entry.principalId))}>${icon(icons.close)}</button>
      </div>`;
  }

  render() {
    const name = this._node ? this._node.name || "My files" : "";
    return html`
      <dialog class="fy fy-dialog" style="width: 600px; padding: 0" aria-labelledby="title" @close=${() => this.dispatchEvent(new CustomEvent("closed"))}>
        <div class="fy-dialog__head">
          <h2 class="fy-dialog__title" id="title">Manage access to “<span class="fy-truncate" title=${name}>${name}</span>”</h2>
          <button class="fy-btn fy-btn--ghost fy-btn--icon" aria-label="Close" @click=${() => this.renderRoot.querySelector("dialog").close()}>${icon(icons.close)}</button>
        </div>
        <div class="fy-dialog__body">
          <div class="fy-row" style="flex-wrap: nowrap">
            <input class="fy-input" name="principal" placeholder="Add people or groups" aria-label="Add people or groups" autocomplete="off" @input=${this._search}>
            <select class="fy-input" name="level" style="width: 120px" aria-label="Access for new people">
              ${levels.map(level => html`<option ?selected=${level === "Write"}>${level}</option>`)}
            </select>
          </div>
          ${this._matches.length > 0 ? html`
            <ul aria-label="Matches" style="list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: var(--space-1)">
              ${this._matches.map(m => html`<li><button class="fy-btn fy-btn--ghost fy-btn--sm" @click=${() => this._add(m)}>
                ${icon(m.kind === "Group" ? icons.people : icons.plus)}${m.name}${m.email ? html` <span class="fy-help">${m.email}</span>` : null}${m.kind === "Group" ? html` <span class="fy-help">Group</span>` : null}
              </button></li>`)}
            </ul>` : null}
          ${this._error ? html`<p class="fy-help" style="color: var(--danger); margin: 0" role="alert">${this._error}</p>` : null}
          ${this._access ? html`
            <div>
              ${this._entry(this._access.owner, true)}
              ${this._access.entries.map(entry => this._entry(entry, false))}
            </div>` : html`<p class="fy-muted">Loading…</p>`}
          <p class="fy-help" style="margin: 0">Access applies to this ${this._node?.kind === "File" ? "file" : "folder and everything in it"}.
            Read: view and download. Write: also upload and create folders. Share: also create share links.
            Manage: also change access. Inherited access is changed on the folder it comes from.</p>
        </div>
        <div class="fy-dialog__foot">
          <button class="fy-btn fy-btn--primary" @click=${() => this.renderRoot.querySelector("dialog").close()}>Done</button>
        </div>
      </dialog>`;
  }
}

customElements.define("fily-access-dialog", AccessDialog);
