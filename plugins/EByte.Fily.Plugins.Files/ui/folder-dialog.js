import { LitElement, html } from "lit";
import { getChildren, getPath } from "./api.js";
import { isShortName } from "./format.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

const canWrite = node => ["Write", "Share", "Manage"].includes(node?.access);

/**
 * Lets the person pick a folder to move or copy into. Open it with
 * pick({ title, action, folderId }); it resolves to the chosen folder's id, or null if cancelled.
 */
class FolderDialog extends LitElement {
  static properties = {
    _title: { state: true },
    _action: { state: true },
    _path: { state: true },
    _folders: { state: true },
    _error: { state: true },
  };

  constructor() {
    super();
    // Empty until pick() opens the dialog; render() runs once before that.
    this._path = [];
    this._folders = [];
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  async pick({ title, action, folderId }) {
    [this._title, this._action, this._path, this._folders, this._error] = [title, action, [], [], null];
    await this.updateComplete;
    const dialog = this.renderRoot.querySelector("dialog");
    dialog.returnValue = "";
    dialog.showModal();
    this._open(folderId);
    return new Promise(resolve => {
      dialog.addEventListener("close", () => resolve(dialog.returnValue || null), { once: true });
    });
  }

  async _open(folderId) {
    try {
      const [path, children] = await Promise.all([getPath(folderId), getChildren(folderId)]);
      [this._path, this._folders, this._error] = [path, children.filter(n => n.kind === "Folder"), null];
    } catch (error) {
      this._error = error.message;
    }
  }

  get _folder() {
    return this._path.at(-1);
  }

  _crumb(folder) {
    return folder.parentId ? folder.name : folder.ownerId === window.fily.user.id ? "My files" : "Shared";
  }

  _choose() {
    this.renderRoot.querySelector("dialog").close(this._folder.id);
  }

  _close() {
    this.renderRoot.querySelector("dialog").close();
  }

  render() {
    return html`
      <dialog class="fy fy-dialog" style="width: 480px; padding: 0" aria-labelledby="title">
        <div class="fy-dialog__head">
          <h2 class="fy-dialog__title" id="title">${this._title}</h2>
          <button type="button" class="fy-btn fy-btn--ghost fy-btn--icon" aria-label="Close" @click=${this._close}>${icon(icons.close)}</button>
        </div>
        <div class="fy-dialog__body">
          <nav class="fy-crumbs" aria-label="Folder path">
            ${this._path.map((folder, i) => i === this._path.length - 1
              ? html`<span aria-current="page" title=${this._crumb(folder)}>${this._crumb(folder)}</span>`
              : html`<a href="#" @click=${e => { e.preventDefault(); this._open(folder.id); }} title=${this._crumb(folder)} ?data-short=${isShortName(this._crumb(folder))}>${this._crumb(folder)}</a><span class="fy-sep">/</span>`)}
          </nav>
          <table class="fy-files">
            <tbody>
              ${this._folders.map(folder => html`
                <tr style="cursor: pointer" @click=${e => { e.preventDefault(); this._open(folder.id); }}>
                  <td class="fy-name">
                    <span><span class="fy-folder">${icon(icons.folder)}</span>
                    <a class="fy-truncate" href="#" style="color: inherit" title=${folder.name}>${folder.name}</a></span>
                  </td>
                </tr>`)}
            </tbody>
          </table>
          ${this._folder && this._folders.length === 0 ? html`<p class="fy-muted" style="margin: 0">No folders in here.</p>` : null}
          ${this._error ? html`<p class="fy-help" style="color: var(--danger); margin: 0" role="alert">${this._error}</p>` : null}
        </div>
        <div class="fy-dialog__foot">
          <button type="button" class="fy-btn fy-btn--ghost" @click=${this._close}>Cancel</button>
          <button type="button" class="fy-btn fy-btn--primary" ?disabled=${!canWrite(this._folder)} @click=${this._choose}>${this._action}</button>
        </div>
      </dialog>`;
  }
}

customElements.define("fily-folder-dialog", FolderDialog);
