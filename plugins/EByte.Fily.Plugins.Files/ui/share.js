import { LitElement, html } from "lit";
import { formatSize, isShortName } from "./format.js";
import { publicApi } from "./public-api.js";
import { icons } from "./icons.js";
import { fileIcon } from "./preview.js";
import { icon } from "./svg-icon.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" });

/**
 * The public page of a share link at /s/{token}, for anyone who has the link: the password form if
 * the link has one, then the shared file, or the shared folder to browse (?folder={id}) and download
 * from. Renders without a shadow root: the page links the design system's stylesheet.
 */
class SharePage extends LitElement {
  static properties = {
    _share: { state: true },
    _folder: { state: true },
    _error: { state: true },
    _passwordError: { state: true },
  };

  constructor() {
    super();
    this._api = publicApi(location.pathname.split("/")[2] ?? "");
  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    addEventListener("popstate", () => this._loadFolder());
    this._load();
  }

  async _load() {
    try {
      this._share = await this._api.getShare();
      document.title = `${this._share.node.name} · Fily`;
      if (!this._share.locked) {
        await this._loadFolder();
      }
    } catch (error) {
      this._error = error.status === 404 ? "This link does not exist or has expired. Ask the person who sent it for a new one." : error.message;
    }
  }

  async _loadFolder() {
    if (this._share?.node.kind !== "Folder") {
      return;
    }
    const folderId = new URLSearchParams(location.search).get("folder") ?? this._share.node.id;
    try {
      this._folder = await this._api.getFolder(folderId);
      this._error = null;
    } catch (error) {
      this._error = error.message;
    }
  }

  async _unlock(e) {
    e.preventDefault();
    try {
      await this._api.unlock(e.target.elements.password.value);
      this._passwordError = null;
      await this._load();
    } catch (error) {
      this._passwordError = error.message;
    }
  }

  _open(e, folderId) {
    // Folders open in the page; the address keeps the folder, so reloading and Back work.
    e.preventDefault();
    const url = new URL(location.href);
    url.search = folderId === this._share.node.id ? "" : `?folder=${folderId}`;
    history.pushState(null, "", url);
    this._loadFolder();
  }

  _summary() {
    const share = this._share;
    const kind = share.node.kind === "Folder" ? "folder" : "file";
    return html`${share.sharedBy} shared the ${kind} “${share.node.name}” with you.`;
  }

  _meta() {
    const share = this._share;
    return `Shared by ${share.sharedBy}${share.expires ? ` · Link expires ${dateFormat.format(new Date(share.expires))}` : ""}`;
  }

  _locked() {
    return html`
      <section class="fy-panel" style="width: 100%; max-width: 440px; padding: var(--space-6)">
        <form class="fy-stack" style="gap: var(--space-4)" @submit=${this._unlock}>
          <span style="color: var(--accent); display: inline-flex">${icon(icons.lock)}</span>
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">This link is protected</h1>
          <p class="fy-help" style="margin: 0; overflow-wrap: anywhere">${this._summary()} Enter the password you received to open it.</p>
          <label class="fy-field ${this._passwordError ? "fy-field--error" : ""}">
            <span class="fy-label">Password</span>
            <input class="fy-input" type="password" name="password" required autocomplete="current-password" autofocus>
            ${this._passwordError ? html`<span class="fy-help" role="alert">${this._passwordError}</span>` : null}
          </label>
          <button class="fy-btn fy-btn--primary" style="align-self: flex-start">Open ${this._share.node.kind === "Folder" ? "folder" : "file"}</button>
        </form>
      </section>`;
  }

  _listing() {
    // A file and a folder get the same page: the head with name and Download all, then the list.
    const share = this._share;
    const isFolder = share.node.kind === "Folder";
    const folder = isFolder ? this._folder : { path: [share.node], children: [share.node] };
    if (!folder) {
      return html`<p class="fy-muted">Loading…</p>`;
    }
    const current = folder.path.at(-1);
    return html`
      <section class="fy-panel" style="width: 100%; max-width: 1120px; min-width: 0">
        <div class="fy-panel__head" style="gap: var(--space-4)">
          <div style="display: flex; flex-direction: column; gap: 2px; min-width: 0">
            ${folder.path.length > 1 ? html`
              <nav class="fy-crumbs" aria-label="Folder path" style="flex-wrap: wrap; font-size: inherit; line-height: inherit">
                ${folder.path.map((node, i) => i === folder.path.length - 1
                  ? html`<span aria-current="page" style="padding: 0" title=${node.name}>${node.name}</span>`
                  : html`<a href="?folder=${node.id}" style="padding: 0" title=${node.name} ?data-short=${isShortName(node.name)} @click=${e => this._open(e, node.id)}>${node.name}</a><span class="fy-sep">/</span>`)}
              </nav>` : html`<h1 style="margin: 0; font-size: inherit; line-height: inherit; overflow-wrap: anywhere">${current.name}</h1>`}
            <span class="fy-help" style="font-weight: 400">${this._meta()}</span>
          </div>
          <a class="fy-btn fy-btn--secondary fy-btn--sm" style="text-decoration: none"
            href=${isFolder ? this._api.zipUrl([current.id]) : this._api.contentUrl(current.id)} download=${isFolder ? "" : current.name}
            title=${isFolder ? "Download this folder as a ZIP file" : "Download the file"}>${icon(icons.download)}Download all</a>
        </div>
        <div style="overflow-x: auto">
          <table class="fy-files">
            <thead><tr><th>Name</th><th>Size</th><th>Modified</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Download</span></th></tr></thead>
            <tbody>
              ${folder.children.map(node => html`
                <tr>
                  <td class="fy-name">
                    ${node.kind === "Folder"
                      ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a class="fy-truncate" href="?folder=${node.id}" title=${node.name} @click=${e => this._open(e, node.id)}>${node.name}</a></span>`
                      : html`<span>${fileIcon(node, id => this._api.thumbnailUrl(id))}<a class="fy-truncate" href=${this._api.contentUrl(node.id)} download=${node.name} title=${node.name}>${node.name}</a></span>`}
                  </td>
                  <td>${node.kind === "Folder" ? `${node.itemCount ?? 0} ${node.itemCount === 1 ? "item" : "items"}` : formatSize(node.size)}</td>
                  <td>${dateFormat.format(new Date(node.modified))}</td>
                  <td>${node.kind === "File" ? html`
                    <a class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" href=${this._api.contentUrl(node.id)} download=${node.name}
                      aria-label="Download ${node.name}" title="Download">${icon(icons.download)}</a>` : html`
                    <a class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" href=${this._api.zipUrl([node.id])} download
                      aria-label="Download ${node.name} as a ZIP file" title="Download as ZIP">${icon(icons.download)}</a>`}</td>
                </tr>`)}
            </tbody>
          </table>
        </div>
        ${folder.children.length === 0 ? html`<p class="fy-muted" style="padding: 0 var(--space-4)">This folder is empty.</p>` : null}
      </section>`;
  }

  render() {
    let content;
    if (this._error) {
      content = html`<section class="fy-panel" style="width: 100%; max-width: 440px; padding: var(--space-6)" role="alert">${this._error}</section>`;
    } else if (!this._share) {
      content = html`<p class="fy-muted">Loading…</p>`;
    } else if (this._share.locked) {
      content = this._locked();
    } else {
      content = this._listing();
    }

    return html`
      <div style="min-height: 100vh; padding: var(--space-6); box-sizing: border-box; display: flex; flex-direction: column; align-items: center; gap: var(--space-6)">
        <div style="width: 100%; max-width: 1120px; display: flex; align-items: center; gap: var(--space-2); font-weight: 600; font-size: 16px">
          <span aria-hidden="true" style="display: inline-grid; place-items: center; width: 28px; height: 28px; border-radius: var(--radius-md); background: var(--primary); color: var(--on-primary)">F</span>Fily
        </div>
        ${content}
      </div>`;
  }
}

customElements.define("fily-share-page", SharePage);
