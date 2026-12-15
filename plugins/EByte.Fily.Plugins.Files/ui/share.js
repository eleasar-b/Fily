import { LitElement, html } from "lit";
import { formatSize } from "./format.js";
import { publicApi } from "./public-api.js";
import { icons } from "./icons.js";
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
    return html`${share.sharedBy} shared the ${kind} “${share.node.name}” with you.${share.expires
      ? ` The link works until ${dateFormat.format(new Date(share.expires))}.` : ""}`;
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

  _file() {
    const file = this._share.node;
    return html`
      <section class="fy-panel" style="width: 100%; max-width: 560px; padding: var(--space-6)">
        <div class="fy-stack" style="gap: var(--space-4)">
          <p class="fy-help" style="margin: 0; overflow-wrap: anywhere">${this._summary()}</p>
          <div class="fy-row" style="flex-wrap: nowrap">
            ${icon(icons.file)}
            <span style="flex: 1; min-width: 0; font-weight: 600; overflow-wrap: anywhere">${file.name}</span>
            <span class="fy-muted">${formatSize(file.size)}</span>
          </div>
          <a class="fy-btn fy-btn--primary" style="align-self: flex-start; text-decoration: none" href=${this._api.contentUrl(file.id)} download=${file.name}>
            ${icon(icons.download)}Download</a>
        </div>
      </section>`;
  }

  _folderView() {
    const folder = this._folder;
    if (!folder) {
      return html`<p class="fy-muted">Loading…</p>`;
    }
    return html`
      <section class="fy-panel" style="width: 100%; max-width: 1120px; min-width: 0">
        <div class="fy-panel__head" style="font-weight: 400">
          <nav class="fy-crumbs" aria-label="Folder path" style="flex-wrap: wrap">
            ${folder.path.map((node, i) => i === folder.path.length - 1
              ? html`<span aria-current="page" title=${node.name}>${node.name}</span>`
              : html`<a href="?folder=${node.id}" @click=${e => this._open(e, node.id)} title=${node.name}>${node.name}</a><span class="fy-sep">/</span>`)}
          </nav>
          <a class="fy-btn fy-btn--secondary fy-btn--sm" style="text-decoration: none" href=${this._api.zipUrl([folder.path.at(-1).id])}
            download title="Download this folder as a ZIP file">${icon(icons.download)}Download all</a>
        </div>
        <p class="fy-help" style="margin: 0; padding: var(--space-3) var(--space-4) 0; overflow-wrap: anywhere">${this._summary()}</p>
        <div style="overflow-x: auto">
          <table class="fy-files">
            <thead><tr><th>Name</th><th>Size</th><th>Modified</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Download</span></th></tr></thead>
            <tbody>
              ${folder.children.map(node => html`
                <tr>
                  <td class="fy-name">
                    ${node.kind === "Folder"
                      ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a class="fy-truncate" href="?folder=${node.id}" style="color: inherit" title=${node.name} @click=${e => this._open(e, node.id)}>${node.name}</a></span>`
                      : html`<span>${icon(icons.file)}<a class="fy-truncate" href=${this._api.contentUrl(node.id)} download=${node.name} style="color: inherit" title=${node.name}>${node.name}</a></span>`}
                  </td>
                  <td>${node.kind === "Folder" ? "" : formatSize(node.size)}</td>
                  <td>${dateFormat.format(new Date(node.modified))}</td>
                  <td>${node.kind === "File" ? html`
                    <a class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" href=${this._api.contentUrl(node.id)} download=${node.name}
                      aria-label="Download ${node.name}" title="Download">${icon(icons.download)}</a>` : null}</td>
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
      content = this._share.node.kind === "File" ? this._file() : this._folderView();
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
