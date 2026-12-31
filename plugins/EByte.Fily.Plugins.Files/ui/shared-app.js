import { LitElement, html } from "lit";
import { formatSize } from "./format.js";
import { contentUrl, getShared, thumbnailUrl } from "./api.js";
import { icons } from "./icons.js";
import { fileIcon } from "./preview.js";
import { icon } from "./svg-icon.js";

/** Shared with me: the folders and files others have given the person access to. */
class SharedApp extends LitElement {
  static properties = {
    route: {},
    _nodes: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
    getShared().then(nodes => { this._nodes = nodes; }, error => { this._error = error.message; });
  }

  render() {
    return html`
      <div class="fy fy-stack">
        <div class="fy-shell__bar">
          <h1 style="margin: 0; font-size: 22px; line-height: 28px; font-weight: 600">Shared with me</h1>
        </div>
        ${this._error ? html`<p class="fy-help" style="color: var(--danger)" role="alert">${this._error}</p>` : null}
        ${!this._nodes ? null : this._nodes.length === 0 ? html`
          <div class="fy-empty">
            <span class="fy-empty__icon">${icon(icons.people)}</span>
            <h2 class="fy-empty__title">Nothing shared with you yet</h2>
            <p>Folders and files that others share with you show up here.</p>
          </div>` : html`
        <table class="fy-files">
          <thead><tr><th>Name</th><th>Size</th><th>Access</th></tr></thead>
          <tbody>
            ${(this._nodes ?? []).map(node => html`
              <tr>
                <td class="fy-name">
                  ${node.kind === "Folder"
                    ? html`<span><span class="fy-folder">${icon(icons.folder)}</span><a class="fy-truncate" href="/files/${node.id}" style="color: inherit" title=${node.name}>${node.name}</a></span>`
                    : html`<span>${fileIcon(node, thumbnailUrl)}<a class="fy-truncate" href=${contentUrl(node.id)} download=${node.name} style="color: inherit" title=${node.name}>${node.name}</a></span>`}
                </td>
                <td>${node.kind === "Folder" ? "" : formatSize(node.size)}</td>
                <td>${node.access}</td>
              </tr>`)}
          </tbody>
        </table>`}
      </div>`;
  }
}

customElements.define("fily-shared-app", SharedApp);
