import { LitElement, html } from "lit";
import { formatSize } from "./format.js";
import { emptyTrash, getTrash, getTrashRetention, removeFromTrash, restoreNode } from "./api.js";
import { fileTypeIcon } from "./file-types.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

/** The trash: what the person deleted or what was deleted in their space, with restore and remove for good. */
class TrashApp extends LitElement {
  static properties = {
    route: {},
    _items: { state: true },
    _confirming: { state: true },
    _retentionDays: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    void this._load();
    getTrashRetention().then(r => { this._retentionDays = r.days; }, () => {});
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
      window.fily.toast(error.message, { kind: "error" });
      return;
    }
    await this._load();
  }

  _location(item) {
    // The top of another person's home folder has no name the person knows.
    return item.location || (item.ownerId === window.fily.user.id ? "My files" : "Shared");
  }

  render() {
    const items = this._items ?? [];
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Trash</h1>
          <div class="fy-row">
            ${this._confirming === "all" ? html`
              <button class="fy-btn fy-btn--danger" @click=${() => this._run(emptyTrash)}>Empty trash</button>
              <button class="fy-btn fy-btn--ghost" @click=${() => { this._confirming = null; }}>Cancel</button>` : html`
              <button class="fy-btn fy-btn--secondary" ?disabled=${items.length === 0} @click=${() => { this._confirming = "all"; }}>
                ${icon(icons.trash)}Empty trash
              </button>`}
          </div>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        ${!this._items ? null : this._items.length === 0 ? html`
          <div class="fy-empty">
            <span class="fy-empty__icon">${icon(icons.trash)}</span>
            <h2 class="fy-empty__title">The trash is empty</h2>
            <p>${this._retentionDays
              ? `Folders and files you delete stay here for ${this._retentionDays} ${this._retentionDays === 1 ? "day" : "days"}.`
              : "Folders and files you delete stay here for a while."}</p>
          </div>` : html`
        <table class="fy-files">
          <thead><tr><th>Name</th><th>Size</th><th>From</th><th>Deleted</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th></tr></thead>
          <tbody>
            ${items.map(item => html`
              <tr>
                <td class="fy-name">
                  <span>${item.kind === "Folder" ? html`<span class="fy-folder">${icon(icons.folder)}</span>` : icon(fileTypeIcon(item.name))}<span class="fy-truncate" title=${item.name}>${item.name}</span></span>
                </td>
                <td>${item.kind === "Folder" ? `${item.itemCount ?? 0} ${item.itemCount === 1 ? "item" : "items"}` : formatSize(item.size)}</td>
                <td>${this._location(item)}</td>
                <td>${dateFormat.format(new Date(item.trashed))}</td>
                <td>
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Restore ${item.name}" title="Restore"
                    @click=${() => this._run(() => restoreNode(item.id))}>${icon(icons.restore)}</button>
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Delete ${item.name} for good" title="Delete for good"
                    @click=${() => this._run(() => removeFromTrash(item.id))}>${icon(icons.trash)}</button>
                </td>
              </tr>`)}
          </tbody>
        </table>`}
        ${this._retentionDays && items.length > 0 ? html`
          <p class="fy-help fy-row" style="justify-content: center">
            ${icon(icons.info)}<span>Items in the trash are deleted automatically after ${this._retentionDays} ${this._retentionDays === 1 ? "day" : "days"}.</span>
          </p>` : null}
      </div>`;
  }
}

customElements.define("fily-trash-app", TrashApp);
