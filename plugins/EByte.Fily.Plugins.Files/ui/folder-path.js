import { LitElement, html } from "lit";
import { isShortName } from "./format.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/** The name to show for a folder; a home folder has none: the person's own is "My files", another person's is only reachable when shared. */
export function folderName(folder) {
  return folder.parentId ? folder.name : folder.ownerId === window.fily.user.id ? "My files" : "Shared";
}

/**
 * The path to the shown folder, as the page's title or, with openFolder, in a dialog. With more than four folders, those between the
 * first and the last two go into a menu. Renders into the light DOM, so the app's styles apply; the
 * app gives the element the breadcrumb classes.
 */
class FolderPath extends LitElement {
  static properties = {
    /** The folders from the highest to the shown one. */
    path: { attribute: false },
    /** Returns the { dragover, dragleave, drop } handlers of a folder that rows can be dragged onto. */
    dropHandlers: { attribute: false },
    /** The id of the folder that rows are dragged over now. */
    dropTarget: { attribute: false },
    /** Called with a folder of the path that is clicked, in place of going to its page. */
    openFolder: { attribute: false },
    _open: { state: true },
  };

  constructor() {
    super();
    this.path = [];
    this.dropHandlers = () => ({});
    this._closeOutside = e => {
      if (!e.composedPath().includes(this.querySelector(".fy-crumbs__more"))) {
        this._open = false;
      }
    };
  }

  createRenderRoot() {
    return this;
  }

  connectedCallback() {
    super.connectedCallback();
    document.addEventListener("click", this._closeOutside);
  }

  disconnectedCallback() {
    super.disconnectedCallback();
    document.removeEventListener("click", this._closeOutside);
  }

  willUpdate(changed) {
    if (changed.has("path")) {
      this._open = false;
    }
  }

  async _toggle() {
    this._open = !this._open;
    await this.updateComplete;
    this.querySelector('[role="menuitem"]')?.focus();
  }

  _menuKey(e) {
    const items = [...this.querySelectorAll('[role="menuitem"]')];
    if (e.key === "Escape") {
      // Closes only the menu, not a dialog around it.
      e.preventDefault();
      this._open = false;
      this.querySelector(".fy-crumbs__more button").focus();
    } else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
      e.preventDefault();
      items[(items.indexOf(e.target) + (e.key === "ArrowDown" ? 1 : items.length - 1)) % items.length].focus();
    } else if (e.key === "Tab") {
      this._open = false;
    }
  }

  _clicked(e, folder) {
    if (this.openFolder) {
      e.preventDefault();
      this.openFolder(folder);
    }
  }

  _link(folder) {
    const { dragover, dragleave, drop } = this.dropHandlers(folder);
    return html`<a href="/files/${folder.id}" title=${folderName(folder)} ?data-short=${isShortName(folderName(folder))} style=${this.dropTarget === folder.id ? "outline: 2px solid var(--primary)" : ""}
      @click=${e => this._clicked(e, folder)} @dragover=${dragover} @dragleave=${dragleave} @drop=${drop}>${folderName(folder)}</a><span class="fy-sep">/</span>`;
  }

  _more(folders) {
    const label = `Show ${folders.length} more folders`;
    return html`
      <span class="fy-crumbs__more">
        <button type="button" class="fy-btn fy-btn--ghost" aria-label=${label} title=${label} aria-haspopup="menu" aria-expanded=${this._open ? "true" : "false"} @click=${this._toggle}>…</button>
        ${this._open ? html`
          <div class="fy-menu" role="menu" @keydown=${this._menuKey}>
            ${folders.map(folder => html`
              <a role="menuitem" href="/files/${folder.id}" title=${folderName(folder)} @click=${e => this._clicked(e, folder)}>${icon(icons.folder)}<span class="fy-truncate">${folderName(folder)}</span></a>`)}
          </div>` : null}
      </span><span class="fy-sep">/</span>`;
  }

  render() {
    if (this.path.length === 0) {
      return null;
    }
    const above = this.path.slice(0, -1);
    const hidden = above.length > 3 ? above.slice(1, -1) : [];
    const name = folderName(this.path.at(-1));
    return html`${above.slice(0, 1).map(folder => this._link(folder))}${hidden.length > 0 ? this._more(hidden) : null}${above.slice(1 + hidden.length).map(folder => this._link(folder))}${this.openFolder
      ? html`<span aria-current="page" style="max-width: none" title=${name}>${name}</span>`
      : html`<h1 aria-current="page" title=${name}>${name}</h1>`}`;
  }
}

customElements.define("fily-folder-path", FolderPath);
