import { LitElement, html } from "lit";
import { createFolder } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/**
 * Asks for a name and creates a folder in the folder with the id given to open(folderId). Fires "created" once
 * it exists. Problems with the name appear below the field: characters that are never allowed while typing,
 * the rest on Create, so nobody is told off for a name they have not finished.
 */
class NewFolderDialog extends LitElement {
  static properties = {
    _problem: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  open(folderId) {
    this._folderId = folderId;
    this._problem = null;
    this._input.value = "";
    this.renderRoot.querySelector("dialog").showModal();
  }

  get _input() {
    return this.renderRoot.querySelector("input");
  }

  _close() {
    this.renderRoot.querySelector("dialog").close();
  }

  _typed() {
    this._problem = /[/\\]/.test(this._input.value) ? "A name can’t contain / or \\." : null;
  }

  async _create(e) {
    e.preventDefault();
    const name = this._input.value.trim();
    this._typed();
    if (!name) {
      this._problem = "Enter a folder name.";
    }
    // A second Enter while the first request runs would report the new folder's own name as taken.
    if (!this._problem && !this._creating) {
      this._creating = true;
      try {
        await createFolder(this._folderId, name);
        this._close();
        this.dispatchEvent(new CustomEvent("created"));
      } catch (error) {
        this._problem = error.status === 409 ? "This name is already taken. Choose another one." : error.message;
      } finally {
        this._creating = false;
      }
    }
    if (this._problem) {
      this._input.focus();
    }
  }

  render() {
    return html`
      <dialog class="fy fy-dialog" style="width: 480px; padding: 0" aria-labelledby="title">
        <form novalidate @submit=${this._create}>
          <div class="fy-dialog__head"><h2 class="fy-dialog__title" id="title">New folder</h2></div>
          <div class="fy-dialog__body">
            <div class="fy-field ${this._problem ? "fy-field--error" : ""}">
              <label class="fy-label" for="name">Name</label>
              <input class="fy-input" id="name" autocomplete="off" maxlength="255" autofocus
                aria-invalid=${this._problem ? "true" : "false"} aria-describedby="problem" @input=${this._typed}>
              <span class="fy-help fy-field__problem" id="problem" role="alert">${this._problem ? html`${icon(icons.alert)}${this._problem}` : null}</span>
            </div>
          </div>
          <div class="fy-dialog__foot">
            <button type="button" class="fy-btn fy-btn--ghost" @click=${this._close}>Cancel</button>
            <button class="fy-btn fy-btn--primary">Create</button>
          </div>
        </form>
      </dialog>`;
  }
}

customElements.define("fily-new-folder-dialog", NewFolderDialog);
