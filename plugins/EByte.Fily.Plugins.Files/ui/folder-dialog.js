import { LitElement, html } from "lit";
import { getChildren, getPath } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";
import "./folder-path.js";

const canWrite = node => ["Write", "Share", "Manage"].includes(node?.access);

/**
 * Lets the person pick a folder to move or copy into. Open it with
 * pick({ title, action, folderId, blockedIds }); it resolves to the chosen folder, or null if cancelled.
 */
class FolderDialog extends LitElement {
  static properties = {
    _title: { state: true },
    _action: { state: true },
    _path: { state: true },
    _folders: { state: true },
    _error: { state: true },
    _blockedIds: { state: true },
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

  async pick({ title, action, folderId, blockedIds }) {
    [this._title, this._action, this._path, this._folders, this._error, this._blockedIds] = [title, action, [], [], null, blockedIds];
    await this.updateComplete;
    const dialog = this.renderRoot.querySelector("dialog");
    dialog.returnValue = "";
    dialog.showModal();
    void this._open(folderId);
    return new Promise(resolve => {
      dialog.addEventListener("close", () => resolve(dialog.returnValue ? this._folder : null), { once: true });
    });
  }

  async _open(folderId) {
    this._openingId = folderId;
    try {
      const [path, children] = await Promise.all([getPath(folderId), getChildren(folderId)]);
      // A folder clicked later won the race: its load shows that one.
      if (folderId === this._openingId) {
        [this._path, this._folders, this._error] = [path, children.filter(n => n.kind === "Folder"), null];
        this.renderRoot.querySelector(".list").scrollTop = 0;
      }
    } catch (error) {
      if (folderId === this._openingId) {
        this._error = error.message;
      }
    }
  }

  get _folder() {
    return this._path.at(-1);
  }

  _choose() {
    this.renderRoot.querySelector("dialog").close(this._folder.id);
  }

  _close() {
    this.renderRoot.querySelector("dialog").close();
  }

  render() {
    return html`
      <dialog class="fy fy-dialog" style="width: 480px; padding: 0; overflow: visible" aria-labelledby="title">
        <div class="fy-dialog__head">
          <h2 class="fy-dialog__title" id="title">${this._title}</h2>
        </div>
        <div class="fy-dialog__body">
          <fily-folder-path class="fy-crumbs" style="margin-left: -6px; min-height: 32px" role="navigation" aria-label="Folder path"
            .path=${this._path} .openFolder=${folder => this._open(folder.id)}></fily-folder-path>
          <!-- One height for every folder, so the buttons stay in place; the half row at the end shows that a list goes on. -->
          <div class="list" style="height: min(242px, 50vh); overflow: auto">
          ${this._error ? html`<p class="fy-help" style="color: var(--danger); margin: 0" role="alert">${this._error}</p>` : null}
          ${this._folder && this._folders.length === 0 ? html`
            <div class="fy-empty" style="height: 100%; padding: 0; justify-content: center">
              <span class="fy-empty__icon">${icon(icons.folder)}</span>
              <p class="fy-empty__title">No folders in here</p>
            </div>` : html`
          <table class="fy-files">
            <tbody>
              ${this._folders.map(folder => this._blockedIds.includes(folder.id) ? html`
                <tr aria-disabled="true" style="cursor: not-allowed; opacity: .45" title="A folder can’t go into itself">
                  <td class="fy-name">
                    <span><span class="fy-folder">${icon(icons.folder)}</span><span class="fy-truncate">${folder.name}</span></span>
                  </td>
                </tr>` : html`
                <tr style="cursor: pointer" @click=${e => { e.preventDefault(); void this._open(folder.id); }}>
                  <td class="fy-name">
                    <span><span class="fy-folder">${icon(icons.folder)}</span>
                    <a class="fy-truncate" href="#" style="color: inherit" title=${folder.name}>${folder.name}</a></span>
                  </td>
                </tr>`)}
            </tbody>
          </table>`}
          </div>
        </div>
        <div class="fy-dialog__foot">
          <button type="button" class="fy-btn fy-btn--ghost" @click=${this._close}>Cancel</button>
          <button type="button" class="fy-btn fy-btn--primary" ?disabled=${!canWrite(this._folder)} @click=${this._choose}>${this._action}</button>
        </div>
      </dialog>`;
  }
}

customElements.define("fily-folder-dialog", FolderDialog);
