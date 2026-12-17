import { LitElement, html } from "lit";
import { formatDate, formatSize } from "./format.js";
import { contentUrl, copyNode, createFolder, deleteNode, getChildren, getFolder, getPath, getRoot, moveNode, thumbnailUrl, zipUrl } from "./api.js";
import { icons } from "./icons.js";
import { fileIcon } from "./preview.js";
import { icon } from "./svg-icon.js";
import "./access-dialog.js";
import "./folder-dialog.js";
import "./replace-dialog.js";
import "./share-dialog.js";
import "./upload-list.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "full", timeStyle: "short" });
const canWrite = node => ["Write", "Share", "Manage"].includes(node?.access);
const canShare = node => ["Share", "Manage"].includes(node?.access);

const dragType = "application/x-fily-nodes";

/**
 * The Files app: a folder with its files, breadcrumbs, a new-folder form, uploads, the manage-access
 * and share dialogs, and rename, move, copy and delete for the selected rows (moves also by dragging
 * rows onto a folder or a breadcrumb). Route: "" (the person's home folder) or "/{folderId}".
 */
class FilesApp extends LitElement {
  static properties = {
    route: {},
    _path: { state: true },
    _children: { state: true },
    _error: { state: true },
    _creating: { state: true },
    _loadedRoute: { state: true },
    _selected: { state: true },
    _renaming: { state: true },
    _dropTarget: { state: true },
    _busy: { state: true },
    _dropping: { state: true },
  };

  constructor() {
    super();
    this.route = "";
    this._path = [];
    this._children = [];
    this._selected = new Set();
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
        if (route !== this._loadedRoute) {
          [this._selected, this._renaming] = [new Set(), null];
        }
        const ids = new Set(children.map(n => n.id));
        this._selected = new Set([...this._selected].filter(id => ids.has(id)));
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

  async _filesPicked(e) {
    const files = [...e.target.files];
    e.target.value = "";
    await this._upload(files);
  }

  /** Uploads files into the shown folder, after asking what to do with names that are taken. */
  async _upload(files) {
    const folderId = this._folder.id;
    // Names compare without case, as on the server.
    const existing = new Map(this._children.filter(n => n.kind === "File").map(n => [n.name.toLowerCase(), n]));
    const clashes = files.map(f => existing.get(f.name.toLowerCase())).filter(Boolean);
    let replaceIds = new Map();
    if (clashes.length > 0) {
      const choices = await this.renderRoot.querySelector("fily-replace-dialog").ask(clashes.map(n => n.name));
      if (!choices) {
        return;
      }
      replaceIds = new Map(clashes.filter(n => choices.get(n.name) === "replace").map(n => [files.find(f => f.name.toLowerCase() === n.name.toLowerCase()).name, n.id]));
    }
    this.renderRoot.querySelector("fily-upload-list").add(files, folderId, replaceIds);
  }

  _manageAccess(node) {
    this.renderRoot.querySelector("fily-access-dialog").show(node);
  }

  _share(node) {
    this.renderRoot.querySelector("fily-share-dialog").show(node);
  }

  get _selectedNodes() {
    return this._children.filter(n => this._selected.has(n.id));
  }

  _toggle(node, checked) {
    const selected = new Set(this._selected);
    checked ? selected.add(node.id) : selected.delete(node.id);
    this._selected = selected;
  }

  _toggleAll(checked) {
    this._selected = new Set(checked ? this._children.map(n => n.id) : []);
  }

  /** Runs an action for each node one after another, then reloads; the first failure is shown. */
  async _forEach(nodes, action) {
    this._busy = true;
    const failures = [];
    for (const node of nodes) {
      try {
        await action(node);
      } catch (error) {
        failures.push(`${node.name}: ${error.message}`);
      }
    }
    this._busy = false;
    await this._load();
    if (failures.length > 0) {
      this._error = failures.length === 1 ? failures[0] : `${failures.length} items failed. ${failures[0]}`;
    }
  }

  async _startRenaming() {
    this._renaming = this._selectedNodes[0].id;
    await this.updateComplete;
    const input = this.renderRoot.querySelector("input[name=rename]");
    input.focus();
    // Select the name without its extension, as file managers do.
    const dot = input.value.lastIndexOf(".");
    input.setSelectionRange(0, dot > 0 ? dot : input.value.length);
  }

  async _rename(e, node) {
    e.preventDefault();
    const name = e.target.elements.rename.value.trim();
    this._renaming = null;
    if (name !== node.name) {
      await this._forEach([node], n => moveNode(n.id, { name }));
    }
  }

  async _moveOrCopy(copy) {
    const nodes = this._selectedNodes;
    const what = nodes.length === 1 ? html`“<span class="fy-truncate" title=${nodes[0].name}>${nodes[0].name}</span>”` : `${nodes.length} items`;
    const folderId = await this.renderRoot.querySelector("fily-folder-dialog").pick({
      title: html`${copy ? "Copy" : "Move"} ${what} to`,
      action: copy ? "Copy here" : "Move here",
      folderId: this._folder.id,
    });
    if (folderId) {
      await this._forEach(nodes, n => (copy ? copyNode(n.id, folderId) : moveNode(n.id, { parentId: folderId })));
    }
  }

  async _delete() {
    await this._forEach(this._selectedNodes, n => deleteNode(n.id));
  }

  /** Whether a drag brings files from outside the page, such as from the desktop. */
  _bringsFiles(e) {
    return e.dataTransfer.types.includes("Files") && !e.dataTransfer.types.includes(dragType);
  }

  _filesOver(e) {
    if (this._bringsFiles(e) && canWrite(this._folder)) {
      e.preventDefault();
      e.dataTransfer.dropEffect = "copy";
      this._dropping = true;
    }
  }

  _filesLeave(e) {
    // Leaving into a child element is not leaving the drop area.
    if (!e.currentTarget.contains(e.relatedTarget)) {
      this._dropping = false;
    }
  }

  async _filesDropped(e) {
    if (!this._bringsFiles(e) || !canWrite(this._folder)) {
      return;
    }
    e.preventDefault();
    this._dropping = false;
    // A dropped folder shows up as a file without content; uploading folders is not supported yet.
    const entries = [...e.dataTransfer.items].map(item => item.webkitGetAsEntry?.());
    const files = [...e.dataTransfer.files].filter((_, i) => !entries[i]?.isDirectory);
    if (files.length < e.dataTransfer.files.length) {
      this._error = "Folders cannot be uploaded yet; drop the files inside them instead.";
    }
    if (files.length > 0) {
      await this._upload(files);
    }
  }

  _dragStart(e, node) {
    const ids = this._selected.has(node.id) ? [...this._selected] : [node.id];
    this._dragIds = ids;
    e.dataTransfer.setData(dragType, JSON.stringify(ids));
    e.dataTransfer.effectAllowed = "move";
  }

  _dragOver(e, folder) {
    if (e.dataTransfer.types.includes(dragType) && canWrite(folder) && !this._dragIds?.includes(folder.id) && folder.id !== this._folder?.id) {
      e.preventDefault();
      e.dataTransfer.dropEffect = "move";
      this._dropTarget = folder.id;
    }
  }

  async _drop(e, folder) {
    e.preventDefault();
    this._dropTarget = null;
    const ids = JSON.parse(e.dataTransfer.getData(dragType));
    await this._forEach(this._children.filter(n => ids.includes(n.id)), n => moveNode(n.id, { parentId: folder.id }));
  }

  _dropHandlers(folder) {
    return {
      dragover: e => this._dragOver(e, folder),
      dragleave: () => { this._dropTarget = null; },
      drop: e => this._drop(e, folder),
    };
  }

  _selectionBar() {
    const nodes = this._selectedNodes;
    const removable = canWrite(this._folder) && !this._busy;
    return html`
      <div class="fy-row" style="flex-wrap: nowrap; min-width: 0; min-height: var(--control-height); overflow-x: auto" role="toolbar" aria-label="Selected items">
        <span class="fy-muted" style="white-space: nowrap">${nodes.length} selected</span>
        <button class="fy-btn fy-btn--secondary fy-btn--sm" ?disabled=${!removable || nodes.length !== 1} @click=${this._startRenaming}>${icon(icons.rename)}Rename</button>
        <button class="fy-btn fy-btn--secondary fy-btn--sm" ?disabled=${!removable} @click=${() => this._moveOrCopy(false)}>${icon(icons.move)}Move to…</button>
        <button class="fy-btn fy-btn--secondary fy-btn--sm" ?disabled=${this._busy} @click=${() => this._moveOrCopy(true)}>${icon(icons.copy)}Copy to…</button>
        <a class="fy-btn fy-btn--secondary fy-btn--sm" style="text-decoration: none" download
          href=${nodes.length === 1 && nodes[0].kind === "File" ? contentUrl(nodes[0].id) : zipUrl(nodes.map(n => n.id))}>${icon(icons.download)}Download</a>
        <button class="fy-btn fy-btn--danger fy-btn--sm" ?disabled=${!removable} @click=${this._delete}>${icon(icons.trash)}Delete</button>
        <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Clear selection" title="Clear selection"
          @click=${() => this._toggleAll(false)}>${icon(icons.close)}</button>
      </div>`;
  }

  _nameCell(node) {
    if (this._renaming === node.id) {
      return html`
        <form @submit=${e => this._rename(e, node)}>
          <input class="fy-input" style="max-width: 320px" name="rename" aria-label="New name for ${node.name}" required maxlength="255" .value=${node.name}
            @keydown=${e => { if (e.key === "Escape") { this._renaming = null; } }} @blur=${() => { this._renaming = null; }}>
        </form>`;
    }

    return html`
      ${node.kind === "Folder"
        ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a class="fy-truncate" href="/files/${node.id}" title=${node.name}>${node.name}</a>${this._badge(node)}</span>`
        : html`<span>${fileIcon(node, thumbnailUrl)}<a class="fy-truncate" href=${contentUrl(node.id)} download=${node.name} title=${node.name}>${node.name}</a>${this._badge(node)}</span>`}`;
  }

  _badge(node) {
    if (!node.hasLink && !node.hasGrants) {
      return null;
    }
    const title = [node.hasGrants ? "Shared with people" : null, node.hasLink ? "anyone with the link can open it" : null]
      .filter(Boolean).join("; ");
    return html`<span class="fy-badge fy-badge--shared" title=${title.charAt(0).toUpperCase() + title.slice(1)}>${icon(icons.link)}Shared</span>`;
  }

  _crumb(folder) {
    // A home folder has no name: the person's own is "My files", another person's is only reachable when shared.
    return folder.parentId ? folder.name : folder.ownerId === window.fily.user.id ? "My files" : "Shared";
  }

  render() {
    return html`
      <div class="fy fy-stack" @dragover=${this._filesOver} @dragleave=${this._filesLeave} @drop=${this._filesDropped}>
        <div class="fy-shell__bar">
          <nav class="fy-crumbs" aria-label="Folder path" style=${this._selected.size > 0 ? "flex-shrink: 0" : ""}>
            ${this._path.map((folder, i) => i === this._path.length - 1
              ? html`<span aria-current="page" title=${this._crumb(folder)}>${this._crumb(folder)}</span>`
              : html`<a href="/files/${folder.id}" @dragover=${this._dropHandlers(folder).dragover} @dragleave=${this._dropHandlers(folder).dragleave}
                  @drop=${this._dropHandlers(folder).drop} style=${this._dropTarget === folder.id ? "outline: 2px solid var(--primary)" : ""} title=${this._crumb(folder)}>${this._crumb(folder)}</a><span class="fy-sep">/</span>`)}
          </nav>
          <!-- A selection swaps the folder actions for its own, in the same row, so the table does not move. -->
          ${this._selected.size > 0 ? this._selectionBar() : html`<div class="fy-row">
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
          </div>`}
          <input type="file" multiple hidden @change=${this._filesPicked}>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        ${this._creating ? html`
          <form class="fy-row" @submit=${this._createFolder}>
            <input class="fy-input" style="max-width: 320px" name="name" aria-label="Folder name" placeholder="Folder name" required maxlength="255">
            <button class="fy-btn fy-btn--primary" ?disabled=${!canWrite(this._folder)}>Create</button>
            <button class="fy-btn fy-btn--ghost" type="button" @click=${() => { this._creating = false; }}>Cancel</button>
          </form>` : null}
        <fily-upload-list @uploaded=${this._load}></fily-upload-list>
        ${this._folder && this._children.length === 0 ? html`
          <div class="fy-empty ${canWrite(this._folder) ? "fy-empty--drop" : ""}" ?data-active=${this._dropping}>
            <span class="fy-empty__icon">${icon(canWrite(this._folder) ? icons.upload : icons.folder)}</span>
            <h2 class="fy-empty__title">This folder is empty</h2>
            <p>${canWrite(this._folder) ? "Drop files here or use Upload to add some." : "Nothing has been added to this folder yet."}</p>
          </div>` : html`
        ${canWrite(this._folder) ? html`
          <div class="fy-dropzone" ?data-active=${this._dropping}>
            ${icon(icons.upload)}<span>Drop files here to upload.</span>
          </div>` : null}
        <table class="fy-files">
          <thead><tr>
            <th><input type="checkbox" class="fy-check" aria-label="Select all"
              .checked=${this._children.length > 0 && this._selected.size === this._children.length} @change=${e => this._toggleAll(e.target.checked)}></th>
            <th>Name</th><th>Size</th><th>Modified</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th>
          </tr></thead>
          <tbody>
            ${this._children.map(node => html`
              <tr aria-selected=${this._selected.has(node.id)} draggable=${canWrite(this._folder) ? "true" : "false"}
                @dragstart=${e => this._dragStart(e, node)} @dragend=${() => { this._dragIds = null; }}
                @dragover=${node.kind === "Folder" ? this._dropHandlers(node).dragover : null}
                @dragleave=${node.kind === "Folder" ? this._dropHandlers(node).dragleave : null}
                @drop=${node.kind === "Folder" ? this._dropHandlers(node).drop : null}
                style=${this._dropTarget === node.id ? "outline: 2px solid var(--primary); outline-offset: -2px" : ""}>
                <td><input type="checkbox" class="fy-check" aria-label="Select ${node.name}" .checked=${this._selected.has(node.id)}
                  @change=${e => this._toggle(node, e.target.checked)}></td>
                <td class="fy-name">${this._nameCell(node)}</td>
                <td>${node.kind === "Folder" ? `${node.itemCount ?? 0} ${node.itemCount === 1 ? "item" : "items"}` : formatSize(node.size)}</td>
                <td title=${dateFormat.format(new Date(node.modified))}>${formatDate(node.modified)}</td>
                <td>${canShare(node) ? html`
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Share ${node.name}" title="Share by link"
                    @click=${() => this._share(node)}>${icon(icons.link)}</button>` : null}${node.access === "Manage" ? html`
                  <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Manage access to ${node.name}" title="Manage access"
                    @click=${() => this._manageAccess(node)}>${icon(icons.people)}</button>` : null}</td>
              </tr>`)}
          </tbody>
        </table>`}
        <fily-access-dialog></fily-access-dialog>
        <fily-share-dialog @changed=${this._load}></fily-share-dialog>
        <fily-folder-dialog></fily-folder-dialog>
        <fily-replace-dialog></fily-replace-dialog>
      </div>`;
  }
}

customElements.define("fily-files-app", FilesApp);
