import { LitElement, html } from "lit";
import { formatSize } from "./format.js";
import { emptyTrash, getTrash, removeFromTrash, restoreNode } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

/** The trash: what the person deleted or what was deleted in their space, with restore and remove for good. */
class TrashApp extends LitElement {
  static properties = {
    route: {},
    _items: { state: true },
    _confirming: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    this._load();
  }

  async _load() {
    try {
      [this._items, this._error, this._confirming] = [await getTrash(), null, null];
    } catch (error) {
      this._error = error.message;
    }
  }

  async _run(action) {
    try {
      await action();
    } catch (error) {
      this._error = error.message;
      return;
    }
    await this._load();
  }

  _location(item) {
    // The top of another person's home folder has no name the person knows.
    return item.location || (item.ownerId === window.fily.user.id ? "My files" : "Shared");
  }

  _confirmRow(item) {
    return html`
      <td colspan="2" style="text-align: right">
        <span class="fy-row" style="justify-content: flex-end">
          <span>Delete “${item.name}” for good?</span>
          <button class="fy-btn fy-btn--danger fy-btn--sm" @click=${() => this._run(() => removeFromTrash(item.id))}>Delete</button>
          <button class="fy-btn fy-btn--ghost fy-btn--sm" @click=${() => { this._confirming = null; }}>Cancel</button>
        </span>
      </td>`;
  }

  render() {
    const items = this._items ?? [];
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Trash</h1>
          <div class="fy-row">
            ${this._confirming === "all" ? html`
              <span>Delete everything in the trash for good?</span>
              <button class="fy-btn fy-btn--danger" @click=${() => this._run(emptyTrash)}>Empty trash</button>
              <button class="fy-btn fy-btn--ghost" @click=${() => { this._confirming = null; }}>Cancel</button>` : html`
              <button class="fy-btn fy-btn--secondary" ?disabled=${items.length === 0} @click=${() => { this._confirming = "all"; }}>
                ${icon(icons.trash)}Empty trash
              </button>`}
          </div>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        <table class="fy-files">
          <thead><tr><th>Name</th><th>Size</th><th>From</th><th>Deleted</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th></tr></thead>
          <tbody>
            ${items.map(item => html`
              <tr>
                <td class="fy-name">
                  <span>${item.kind === "Folder" ? html`<span class="fy-folder">${icon(icons.folder)}</span>` : icon(icons.file)}<span class="fy-truncate" title=${item.name}>${item.name}</span></span>
                </td>
                <td>${item.kind === "Folder" ? "" : formatSize(item.size)}</td>
                ${this._confirming === item.id ? this._confirmRow(item) : html`
                  <td>${this._location(item)}</td>
                  <td>${dateFormat.format(new Date(item.trashed))}</td>`}
                <td>
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Restore ${item.name}" title="Restore"
                    @click=${() => this._run(() => restoreNode(item.id))}>${icon(icons.restore)}</button>
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Delete ${item.name} for good" title="Delete for good"
                    @click=${() => { this._confirming = item.id; }}>${icon(icons.trash)}</button>
                </td>
              </tr>`)}
          </tbody>
        </table>
        ${this._items?.length === 0 ? html`<p class="fy-muted">The trash is empty.</p>` : null}
        <p class="fy-help">Deleted folders and files are removed for good after a while; an administrator sets how long.</p>
      </div>`;
  }
}

customElements.define("fily-trash-app", TrashApp);
