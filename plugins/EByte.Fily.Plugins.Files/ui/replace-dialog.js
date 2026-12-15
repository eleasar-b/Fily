import { LitElement, html } from "lit";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/**
 * Asks what to do with uploads whose names are taken in the folder. Open it with ask(names); it
 * resolves to "replace" (the files get the new content), "keep" (the uploads get numbered names, as in
 * "report (2).pdf"), or null if cancelled.
 */
class ReplaceDialog extends LitElement {
  static properties = { _names: { state: true } };

  constructor() {
    super();
    this._names = [];
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  async ask(names) {
    this._names = names;
    await this.updateComplete;
    const dialog = this.renderRoot.querySelector("dialog");
    dialog.returnValue = "";
    dialog.showModal();
    return new Promise(resolve => {
      dialog.addEventListener("close", () => resolve(dialog.returnValue || null), { once: true });
    });
  }

  _close(choice) {
    this.renderRoot.querySelector("dialog").close(choice);
  }

  render() {
    const one = this._names.length === 1;
    return html`
      <dialog class="fy fy-dialog" style="width: 480px; padding: 0" aria-labelledby="title">
        <div class="fy-dialog__head">
          <h2 class="fy-dialog__title" id="title">${one ? `“${this._names[0]}” already exists` : `${this._names.length} files already exist`}</h2>
          <button type="button" class="fy-btn fy-btn--ghost fy-btn--icon" aria-label="Close" @click=${() => this._close()}>${icon(icons.close)}</button>
        </div>
        <div class="fy-dialog__body">
          <p class="fy-help" style="margin: 0">
            Replace ${one ? "it" : "them"} with the new content, or keep both and give the upload${one ? "" : "s"} a new name.
            Replaced content cannot be restored.
          </p>
          ${one ? null : html`<ul class="fy-muted" style="margin: 0; max-height: 160px; overflow: auto">${this._names.map(n => html`<li>${n}</li>`)}</ul>`}
        </div>
        <div class="fy-dialog__foot">
          <button type="button" class="fy-btn fy-btn--ghost" @click=${() => this._close()}>Cancel</button>
          <button type="button" class="fy-btn fy-btn--secondary" @click=${() => this._close("keep")}>Keep both</button>
          <button type="button" class="fy-btn fy-btn--primary" @click=${() => this._close("replace")}>Replace</button>
        </div>
      </dialog>`;
  }
}

customElements.define("fily-replace-dialog", ReplaceDialog);
