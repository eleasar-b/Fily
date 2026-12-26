import { LitElement, html } from "lit";
import { formatDate, formatSize } from "./format.js";
import { contentUrl, getRecent, thumbnailUrl } from "./api.js";
import { locationLink } from "./location-link.js";
import { icons } from "./icons.js";
import { fileIcon } from "./preview.js";
import { icon } from "./svg-icon.js";

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium", timeStyle: "short" });

/** Recent: the files the person may read that changed last, in their own space and in what was shared with them. */
class RecentApp extends LitElement {
  static properties = {
    route: {},
    _files: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    getRecent().then(files => { this._files = files; }, error => { this._error = error.message; });
  }

  render() {
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Recent</h1>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        ${!this._files ? null : this._files.length === 0 ? html`
          <div class="fy-empty">
            <span class="fy-empty__icon">${icon(icons.clock)}</span>
            <h2 class="fy-empty__title">No recent files</h2>
            <p>Files you or others add or change show up here.</p>
          </div>` : html`
        <div style="overflow-x: auto">
          <table class="fy-files">
            <thead><tr><th>Name</th><th>Location</th><th>Size</th><th>Modified</th></tr></thead>
            <tbody>
              ${(this._files ?? []).map(file => html`
                <tr>
                  <td class="fy-name">
                    <span>${fileIcon(file, thumbnailUrl)}<a class="fy-truncate" href=${contentUrl(file.id)} download=${file.name} style="color: inherit" title=${file.name}>${file.name}</a></span>
                  </td>
                  <td>${locationLink(file)}</td>
                  <td>${formatSize(file.size)}</td>
                  <td title=${dateFormat.format(new Date(file.modified))}>${formatDate(file.modified)}</td>
                </tr>`)}
            </tbody>
          </table>
        </div>`}
      </div>`;
  }
}

customElements.define("fily-recent-app", RecentApp);
