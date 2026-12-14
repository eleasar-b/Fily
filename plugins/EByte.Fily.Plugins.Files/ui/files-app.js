import { LitElement, html } from "lit";
import { formatSize } from "./format.js";
import { contentUrl, createFolder, getChildren, getFolder, getPath, getRoot } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";
import "./access-dialog.js";
import "./share-dialog.js";
import "./upload-list.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });
const canWrite = node => ["Write", "Share", "Manage"].includes(node?.access);
const canShare = node => ["Share", "Manage"].includes(node?.access);

/**
 * The Files app: a folder with its files, breadcrumbs, a new-folder form, uploads, and the
 * manage-access and share dialogs. Route: "" (the person's home folder) or "/{folderId}".
 */
class FilesApp extends LitElement {
  static properties = {
    route: {},
    _path: { state: true },
    _children: { state: true },
    _error: { state: true },
    _creating: { state: true },
    _loadedRoute: { state: true },
  };

  constructor() {
    super();
    this.route = "";
    this._path = [];
    this._children = [];
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  willUpdate(changed) {
    if (changed.has("route")) {
      this._load();
    }
  }

  /** The shown folder, or undefined while another one loads, so nothing goes into the wrong folder. */
  get _folder() {
    return this._loadedRoute === this.route ? this._path.at(-1) : undefined;
  }

  async _load() {
    const route = this.route;
    try {
      const folderId = route.split("/")[1];
      const folder = folderId ? await getFolder(folderId) : await getRoot();
      const [path, children] = await Promise.all([getPath(folder.id), getChildren(folder.id)]);
      // A later navigation won the race: its load shows its own folder.
      if (route === this.route) {
        [this._path, this._children, this._error, this._loadedRoute] = [path, children, null, route];
      }
    } catch (error) {
      if (route === this.route) {
        this._error = error.message;
      }
    }
  }

  async _startCreating() {
    this._creating = true;
    await this.updateComplete;
    this.renderRoot.querySelector("input[name=name]").focus();
  }

  async _createFolder(e) {
    e.preventDefault();
    const input = e.target.elements.name;
    try {
      await createFolder(this._folder.id, input.value.trim());
      this._creating = false;
      await this._load();
    } catch (error) {
      this._error = error.message;
    }
  }

  _pickFiles() {
    this.renderRoot.querySelector("input[type=file]").click();
  }

  _filesPicked(e) {
    this.renderRoot.querySelector("fily-upload-list").add([...e.target.files], this._folder.id);
    e.target.value = "";
  }

  _manageAccess(node) {
    this.renderRoot.querySelector("fily-access-dialog").show(node);
  }

  _share(node) {
    this.renderRoot.querySelector("fily-share-dialog").show(node);
  }

  _crumb(folder) {
    // A home folder has no name: the person's own is "Files", another person's is only reachable when shared.
    return folder.parentId ? folder.name : folder.ownerId === window.fily.user.id ? "Files" : "Shared";
  }

  render() {
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <nav class="fy-crumbs" aria-label="Folder path">
            ${this._path.map((folder, i) => i === this._path.length - 1
              ? html`<span aria-current="page">${this._crumb(folder)}</span>`
              : html`<a href="/files/${folder.id}">${this._crumb(folder)}</a><span class="fy-sep">/</span>`)}
          </nav>
          <div class="fy-row">
            ${canShare(this._folder) && this._folder.parentId ? html`
              <button class="fy-btn fy-btn--secondary" @click=${() => this._share(this._folder)}>${icon(icons.link)}Share</button>` : null}
            ${this._folder?.access === "Manage" && this._folder.parentId ? html`
              <button class="fy-btn fy-btn--secondary" @click=${() => this._manageAccess(this._folder)}>${icon(icons.people)}Manage access</button>` : null}
            <button class="fy-btn fy-btn--secondary" @click=${this._startCreating} ?disabled=${!canWrite(this._folder)}>
              ${icon(icons.plus)}New folder
            </button>
            <button class="fy-btn fy-btn--primary" @click=${this._pickFiles} ?disabled=${!canWrite(this._folder)}>
              ${icon(icons.upload)}Upload
            </button>
            <input type="file" multiple hidden @change=${this._filesPicked}>
          </div>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        ${this._creating ? html`
          <form class="fy-row" @submit=${this._createFolder}>
            <input class="fy-input" style="max-width: 320px" name="name" aria-label="Folder name" placeholder="Folder name" required>
            <button class="fy-btn fy-btn--primary" ?disabled=${!canWrite(this._folder)}>Create</button>
            <button class="fy-btn fy-btn--ghost" type="button" @click=${() => { this._creating = false; }}>Cancel</button>
          </form>` : null}
        <fily-upload-list @uploaded=${this._load}></fily-upload-list>
        <table class="fy-files">
          <thead><tr><th>Name</th><th>Size</th><th>Modified</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th></tr></thead>
          <tbody>
            ${this._children.map(node => html`
              <tr>
                <td class="fy-name">
                  ${node.kind === "Folder"
                    ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a href="/files/${node.id}" style="color: inherit">${node.name}</a></span>`
                    : html`<span>${icon(icons.file)}<a href=${contentUrl(node.id)} download=${node.name} style="color: inherit">${node.name}</a></span>`}
                  ${node.hasLink ? html`<span class="fy-badge fy-badge--shared" title="Anyone with the link can open it">${icon(icons.link)}Link</span>` : null}
                </td>
                <td>${node.kind === "Folder" ? "" : formatSize(node.size)}</td>
                <td>${dateFormat.format(new Date(node.modified))}</td>
                <td>${canShare(node) ? html`
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Share ${node.name}" title="Share by link"
                    @click=${() => this._share(node)}>${icon(icons.link)}</button>` : null}${node.access === "Manage" ? html`
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Manage access to ${node.name}" title="Manage access"
                    @click=${() => this._manageAccess(node)}>${icon(icons.people)}</button>` : null}</td>
              </tr>`)}
          </tbody>
        </table>
        ${this._folder && this._children.length === 0 ? html`<p class="fy-muted">This folder is empty.</p>` : null}
        <fily-access-dialog></fily-access-dialog>
        <fily-share-dialog @changed=${this._load}></fily-share-dialog>
      </div>`;
  }
}

customElements.define("fily-files-app", FilesApp);
