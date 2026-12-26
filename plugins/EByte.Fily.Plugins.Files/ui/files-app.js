import { LitElement, html } from "lit";
import { live } from "lit/directives/live.js";
import { formatDate, formatSize } from "./format.js";
import { contentUrl, copyNode, deleteNode, getChildren, getFolder, getPath, getRoot, moveNode, zipUrl } from "./api.js";
import { folderName } from "./folder-path.js";
import { icons } from "./icons.js";
import { problemLine, refusedProblem, typedProblem } from "./name-problem.js";
import { icon } from "./svg-icon.js";
import "./access-dialog.js";
import "./folder-dialog.js";
import "./new-folder-dialog.js";
import "./replace-dialog.js";
import "./share-dialog.js";
import "./upload-list.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "full", timeStyle: "short" });
const canWrite = node => ["Write", "Share", "Manage"].includes(node?.access);
const canShare = node => ["Share", "Manage"].includes(node?.access);

const dragType = "application/x-fily-nodes";

/**
 * The Files app: a folder with its files, its path, a filter, uploads, the new-folder, manage-access
 * and share dialogs, and rename, move, copy and delete for the selected rows (moves also by dragging
 * rows onto a folder or a breadcrumb). Route: "" (the person's home folder) or "/{folderId}".
 */
class FilesApp extends LitElement {
  static properties = {
    route: {},
    _path: { state: true },
    _children: { state: true },
    _error: { state: true },
    _loadedRoute: { state: true },
    _selected: { state: true },
    _renaming: { state: true },
    _renameProblem: { state: true },
    _dropTarget: { state: true },
    _busy: { state: true },
    _dropping: { state: true },
    _query: { state: true },
  };

  constructor() {
    super();
    this.route = "";
    this._path = [];
    this._children = [];
    this._selected = new Set();
    this._query = "";
    // Ctrl+F goes to the filter; pressed again while there, or with a dialog open, the browser's own find opens.
    this._onKey = e => {
      const input = this.renderRoot.querySelector(".fy-filter input");
      const dialogOpen = [...this.renderRoot.querySelectorAll("fily-access-dialog, fily-share-dialog, fily-folder-dialog, fily-new-folder-dialog, fily-replace-dialog")]
        .some(d => d.renderRoot.querySelector("dialog[open]"));
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "f" && input && !dialogOpen && this.shadowRoot.activeElement !== input) {
        e.preventDefault();
        input.focus();
        input.select();
      }
    };
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    addEventListener("keydown", this._onKey);
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    removeEventListener("keydown", this._onKey);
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
          [this._selected, this._renaming, this._query] = [new Set(), null, ""];
        }
        [this._path, this._children, this._error, this._loadedRoute] = [path, children, null, route];
        this._dropHiddenFromSelection();
      }
    } catch (error) {
      if (route === this.route) {
        this._error = error.message;
      }
    }
  }

  _newFolder() {
    this.renderRoot.querySelector("fily-new-folder-dialog").open(this._folder.id);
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

  /** The folders and files that match the filter. */
  get _shown() {
    const query = this._query.trim().toLowerCase();
    return this._children.filter(n => n.name.toLowerCase().includes(query));
  }

  _filter(query) {
    this._query = query;
    this._dropHiddenFromSelection();
  }

  /** Keeps only shown rows selected, so an action such as Delete never reaches one the person cannot see. */
  _dropHiddenFromSelection() {
    const ids = new Set(this._shown.map(n => n.id));
    this._selected = new Set([...this._selected].filter(id => ids.has(id)));
  }

  get _selectedNodes() {
    return this._children.filter(n => this._selected.has(n.id));
  }

  _toggle(node, checked) {
    const selected = new Set(this._selected);
    checked ? selected.add(node.id) : selected.delete(node.id);
    this._selected = selected;
  }

  /** Selects every shown row, or clears the selection if there is one. */
  _toggleAll() {
    this._selected = new Set(this._selected.size === 0 ? this._shown.map(n => n.id) : []);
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
    [this._renaming, this._renameProblem] = [this._selectedNodes[0].id, null];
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
    if (name === node.name) {
      this._renaming = null;
      return;
    }

    this._renameProblem = name ? typedProblem(name) : "Enter a name.";
    if (this._renameProblem || this._busy) {
      return;
    }

    this._busy = true;
    try {
      await moveNode(node.id, { name });
      this._renaming = null;
      await this._load();
    } catch (error) {
      // Without the field, left meanwhile, the page itself has to say it.
      this[this._renaming === node.id ? "_renameProblem" : "_error"] = refusedProblem(error);
    } finally {
      this._busy = false;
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
    const button = (label, path, enabled, action, style = "secondary") => html`
      <button class="fy-btn fy-btn--${style}" aria-label=${label} title=${label} ?disabled=${!enabled} @click=${action}>${icon(path)}<span class="fy-listbar__label">${label}</span></button>`;
    return html`
      <div class="fy-listbar__actions" role="toolbar" aria-label="${nodes.length} selected">
        ${button("Rename", icons.rename, removable && nodes.length === 1, this._startRenaming)}
        ${button("Move", icons.move, removable, () => this._moveOrCopy(false))}
        ${button("Copy", icons.copy, !this._busy, () => this._moveOrCopy(true))}
        <a class="fy-btn fy-btn--secondary" style="text-decoration: none" download aria-label="Download" title="Download"
          href=${nodes.length === 1 && nodes[0].kind === "File" ? contentUrl(nodes[0].id) : zipUrl(nodes.map(n => n.id))}>${icon(icons.download)}<span class="fy-listbar__label">Download</span></a>
        ${button("Delete", icons.trash, removable, this._delete, "danger")}
      </div>`;
  }

  /** The row above the table: what can be done with the selected rows, and the filter. */
  _listBar() {
    return html`
      <div class="fy-listbar">
        ${this._selected.size > 0 ? this._selectionBar() : null}
        <label class="fy-filter">${icon(icons.filter)}<input class="fy-input" placeholder="Filter this folder" aria-label="Filter this folder" autocomplete="off"
          .value=${live(this._query)} @input=${e => this._filter(e.target.value)}><span aria-hidden="true"><kbd>Ctrl</kbd><kbd>F</kbd></span></label>
      </div>`;
  }

  /** Covers the list while files are dragged over the page. */
  _dropOverlay() {
    return html`
      <div class="fy-dropoverlay">
        <div class="fy-dropoverlay__label">
          <span class="fy-dropoverlay__icon">${icon(icons.upload)}</span>
          <span class="fy-truncate">Drop to upload to ${folderName(this._folder)}</span>
        </div>
      </div>`;
  }

  _nameCell(node) {
    if (this._renaming === node.id) {
      return html`
        <form class="fy-field ${this._renameProblem ? "fy-field--error" : ""}" style=${this._renameProblem ? "padding: var(--space-2) 0" : ""} novalidate @submit=${e => this._rename(e, node)}>
          <input class="fy-input" style="max-width: 320px" name="rename" aria-label="New name for ${node.name}" maxlength="255" .value=${node.name}
            aria-invalid=${this._renameProblem ? "true" : "false"} aria-describedby="problem" @input=${e => { this._renameProblem = typedProblem(e.target.value); }}
            @keydown=${e => { if (e.key === "Escape") { this._renaming = null; } }} @blur=${() => { this._renaming = null; }}>
          ${this._renameProblem ? problemLine(this._renameProblem) : null}
        </form>`;
    }

    return html`
      ${node.kind === "Folder"
        ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a class="fy-truncate" href="/files/${node.id}" title=${node.name}>${node.name}</a>${this._badge(node)}</span>`
        : html`<span>${icon(icons.file)}<a class="fy-truncate" href=${contentUrl(node.id)} download=${node.name} title=${node.name}>${node.name}</a>${this._badge(node)}</span>`}`;
  }

  _badge(node) {
    if (!node.hasLink && !node.hasGrants) {
      return null;
    }
    const title = [node.hasGrants ? "Shared with people" : null, node.hasLink ? "anyone with the link can open it" : null]
      .filter(Boolean).join("; ");
    return html`<span class="fy-badge fy-badge--shared" title=${title.charAt(0).toUpperCase() + title.slice(1)}>${icon(icons.link)}Shared</span>`;
  }

  render() {
    const shown = this._shown;
    const selectAllLabel = this._selected.size > 0 ? "Clear selection" : "Select all";
    return html`
      <div class="fy fy-stack" @dragover=${this._filesOver} @dragleave=${this._filesLeave} @drop=${this._filesDropped}>
        <div class="fy-shell__bar">
          <fily-folder-path class="fy-crumbs fy-crumbs--title" role="navigation" aria-label="Folder path"
            .path=${this._path} .dropTarget=${this._dropTarget} .dropHandlers=${folder => this._dropHandlers(folder)}></fily-folder-path>
          <div class="fy-row">
            ${canShare(this._folder) && this._folder.parentId ? html`
              <button class="fy-btn fy-btn--secondary fy-btn--icon" aria-label="Share this folder" title="Share this folder" @click=${() => this._share(this._folder)}>${icon(icons.link)}</button>` : null}
            ${this._folder?.access === "Manage" && this._folder.parentId ? html`
              <button class="fy-btn fy-btn--secondary fy-btn--icon" aria-label="Manage access to this folder" title="Manage access to this folder" @click=${() => this._manageAccess(this._folder)}>${icon(icons.people)}</button>` : null}
            <button class="fy-btn fy-btn--secondary" @click=${this._newFolder} ?disabled=${!canWrite(this._folder)}>
              ${icon(icons.plus)}New folder
            </button>
            <button class="fy-btn fy-btn--primary" @click=${this._pickFiles} ?disabled=${!canWrite(this._folder)}>
              ${icon(icons.upload)}Upload
            </button>
          </div>
          <input type="file" multiple hidden @change=${this._filesPicked}>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        <!-- The upload panel floats, so its element must not take a gap of the stack. -->
        <fily-upload-list style="display: contents" @uploaded=${this._load}></fily-upload-list>
        ${this._loadedRoute === undefined ? null : this._folder && this._children.length === 0 ? html`
          <div class="fy-empty fy-droptarget">${this._dropping ? this._dropOverlay() : null}
            <span class="fy-empty__icon">${icon(icons.folder)}</span>
            <h2 class="fy-empty__title">This folder is empty</h2>
            <p>${canWrite(this._folder) ? "Drop files here or use Upload to add some." : "Nothing has been added to this folder yet."}</p>
          </div>` : html`
        ${this._listBar()}
        <div class="fy-droptarget">${this._dropping ? this._dropOverlay() : null}
        <table class="fy-files">
          <thead><tr>
            <th><input type="checkbox" class="fy-check" aria-label=${selectAllLabel} title=${selectAllLabel}
              .checked=${live(shown.length > 0 && this._selected.size === shown.length)}
              .indeterminate=${live(this._selected.size > 0 && this._selected.size < shown.length)} @change=${this._toggleAll}></th>
            <th>Name</th><th>Size</th><th>Modified</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th>
          </tr></thead>
          <tbody>
            ${shown.map(node => html`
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
        </table>
        ${shown.length === 0 ? html`<p class="fy-help" role="status">No file or folder matches.</p>` : null}</div>`}
        <fily-access-dialog></fily-access-dialog>
        <fily-share-dialog @changed=${this._load}></fily-share-dialog>
        <fily-folder-dialog></fily-folder-dialog>
        <fily-new-folder-dialog @created=${this._load}></fily-new-folder-dialog>
        <fily-replace-dialog></fily-replace-dialog>
      </div>`;
  }
}

customElements.define("fily-files-app", FilesApp);
