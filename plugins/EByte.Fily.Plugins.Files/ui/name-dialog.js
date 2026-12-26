import { LitElement, html } from "lit";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/**
 * Asks for the name of a new or an existing folder or file. Open it with open({ title, action, name, selected, save }):
 * save(name) sends the name to the server, and "saved" fires once that worked. Problems with the name appear below
 * the field: characters that are never allowed while typing, the rest on the action button, so nobody is told off
 * for a name they have not finished.
 */
class NameDialog extends LitElement {
  static properties = {
    _title: { state: true },
    _action: { state: true },
    _problem: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  /** name is the current name, if there is one; its first selected characters start out selected. */
  open({ title, action, name = "", selected = name.length, save }) {
    [this._title, this._action, this._problem, this._name, this._save] = [title, action, null, name, save];
    this._input.value = name;
    this.renderRoot.querySelector("dialog").showModal();
    this._input.setSelectionRange(0, selected);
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

  async _submit(e) {
    e.preventDefault();
    const name = this._input.value.trim();
    this._typed();
    if (!name) {
      this._problem = "Enter a name.";
    } else if (name === this._name) {
      this._close();
      return;
    }
    // A second Enter while the first request runs would report the name just saved as taken. Each open() brings
    // its own save, so a request still running for a cancelled dialog leaves the next one alone.
    const save = this._save;
    if (!this._problem && this._saving !== save) {
      this._saving = save;
      try {
        await save(name);
        if (save === this._save) {
          this._close();
        }
        this.dispatchEvent(new CustomEvent("saved"));
      } catch (error) {
        if (save === this._save) {
          this._problem = error.status === 409 ? "This name is already taken. Choose another one." : error.message;
        }
      } finally {
        if (this._saving === save) {
          this._saving = null;
        }
      }
    }
    if (this._problem) {
      this._input.focus();
    }
  }

  render() {
    return html`
      <dialog class="fy fy-dialog" style="width: 480px; padding: 0" aria-labelledby="title">
        <form novalidate @submit=${this._submit}>
          <div class="fy-dialog__head"><h2 class="fy-dialog__title" id="title">${this._title}</h2></div>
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
            <button class="fy-btn fy-btn--primary">${this._action}</button>
          </div>
        </form>
      </dialog>`;
  }
}

customElements.define("fily-name-dialog", NameDialog);
