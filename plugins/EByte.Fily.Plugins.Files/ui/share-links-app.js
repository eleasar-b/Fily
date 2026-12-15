import { LitElement, html } from "lit";
import { getMyLinks, removeLink } from "./api.js";
import { icons } from "./icons.js";
import { locationLink } from "./location-link.js";
import { icon } from "./svg-icon.js";
import "./share-dialog.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" });

/** Share links: the public links the person created, with copy, change and remove. */
class ShareLinksApp extends LitElement {
  static properties = {
    route: {},
    _links: { state: true },
    _confirming: { state: true },
    _copied: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    this._load();
  }

  async _load() {
    try {
      [this._links, this._error, this._confirming] = [await getMyLinks(), null, null];
    } catch (error) {
      this._error = error.message;
    }
  }

  async _remove(link) {
    try {
      await removeLink(link.nodeId);
    } catch (error) {
      this._error = error.message;
      return;
    }
    await this._load();
  }

  async _copy(link) {
    try {
      await navigator.clipboard.writeText(location.origin + link.path);
      this._copied = link.nodeId;
    } catch {
      this._error = "Could not copy the link; open it with Change and copy it there.";
    }
  }

  _edit(link) {
    this.renderRoot.querySelector("fily-share-dialog").show({ id: link.nodeId, name: link.name, kind: link.kind });
  }

  _status(link) {
    const badges = [];
    if (link.expires && new Date(link.expires) <= new Date()) {
      badges.push(html`<span class="fy-badge fy-badge--danger">Expired</span>`);
    } else if (link.expires) {
      badges.push(html`<span class="fy-muted">Until ${dateFormat.format(new Date(link.expires))}</span>`);
    }
    if (link.hasPassword) {
      badges.push(html`<span class="fy-badge fy-badge--neutral">${icon(icons.lock)}Password</span>`);
    }
    return badges.length ? html`<span class="fy-row">${badges}</span>` : html`<span class="fy-muted">Anyone with the link</span>`;
  }

  _actions(link) {
    if (this._confirming === link.nodeId) {
      return html`
        <span class="fy-row" style="justify-content: flex-end">
          <span>Remove the link? It stops working at once.</span>
          <button class="fy-btn fy-btn--danger fy-btn--sm" @click=${() => this._remove(link)}>Remove</button>
          <button class="fy-btn fy-btn--ghost fy-btn--sm" @click=${() => { this._confirming = null; }}>Cancel</button>
        </span>`;
    }
    return html`
      <span class="fy-row" style="justify-content: flex-end; flex-wrap: nowrap">
        <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Copy link to ${link.name}" title=${this._copied === link.nodeId ? "Copied" : "Copy link"}
          @click=${() => this._copy(link)}>${icon(this._copied === link.nodeId ? icons.copy : icons.link)}</button>
        <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Change link to ${link.name}" title="Change"
          @click=${() => this._edit(link)}>${icon(icons.rename)}</button>
        <button class="fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon" aria-label="Remove link to ${link.name}" title="Remove link"
          @click=${() => { this._confirming = link.nodeId; }}>${icon(icons.trash)}</button>
      </span>`;
  }

  render() {
    const links = this._links ?? [];
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Share links</h1>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        <div style="overflow-x: auto">
          <table class="fy-files">
            <thead><tr><th>Name</th><th>Location</th><th>Access</th><th>Created</th><th><span class="fy-muted" style="position: absolute; clip: rect(0 0 0 0)">Actions</span></th></tr></thead>
            <tbody>
              ${links.map(link => html`
                <tr>
                  <td class="fy-name">
                    <span>${link.kind === "Folder" ? html`<span class="fy-folder">${icon(icons.folder)}</span>` : icon(icons.file)}${link.name}</span>
                  </td>
                  <td>${locationLink(link)}</td>
                  <td>${this._status(link)}</td>
                  <td>${dateFormat.format(new Date(link.created))}</td>
                  <td>${this._actions(link)}</td>
                </tr>`)}
            </tbody>
          </table>
        </div>
        ${this._links?.length === 0 ? html`<p class="fy-muted">You have no share links. Share a folder or file by link from My files.</p>` : null}
        <fily-share-dialog @changed=${this._load}></fily-share-dialog>
      </div>`;
  }
}

customElements.define("fily-share-links-app", ShareLinksApp);
