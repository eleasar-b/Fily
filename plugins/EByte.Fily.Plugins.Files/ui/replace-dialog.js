import { LitElement, html } from "lit";
import { fileTypeIcon } from "./file-types.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/**
 * Asks what to do with uploads whose names are taken in the folder. Open it with ask(names); it
 * resolves to a Map from each name to "replace" (the file gets the new content) or "keep" (the upload
 * gets a numbered name, as in "report (2).pdf"), or to null if cancelled. With several names, each can
 * be chosen on its own or all at once; "keep" is the default, as it loses nothing.
 */
class ReplaceDialog extends LitElement {
  static properties = { _choices: { state: true } };

  constructor() {
    super();
    this._choices = new Map();
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  async ask(names) {
    this._choices = new Map(names.map(n => [n, "keep"]));
    await this.updateComplete;
    const dialog = this.renderRoot.querySelector("dialog");
    dialog.returnValue = "";
    dialog.showModal();
    return new Promise(resolve => {
      dialog.addEventListener("close", () => resolve(dialog.returnValue ? this._choices : null), { once: true });
    });
  }

  _setAll(choice) {
    this._choices = new Map([...this._choices.keys()].map(n => [n, choice]));
  }

  _set(name, choice) {
    this._choices = new Map(this._choices).set(name, choice);
  }

  _close(choice) {
    if (choice && choice !== "chosen") {
      this._setAll(choice);
    }
    this.renderRoot.querySelector("dialog").close(choice ?? "");
  }

  render() {
    const names = [...this._choices.keys()];
    const one = names.length === 1;
    return html`
      <dialog class="fy fy-dialog" style="width: 520px; padding: 0" aria-labelledby="title">
        <div class="fy-dialog__head">
          <h2 class="fy-dialog__title" id="title">${one ? html`“<span class="fy-truncate" title=${names[0]}>${names[0]}</span>” already exists` : `${names.length} files already exist`}</h2>
          <button type="button" class="fy-btn fy-btn--ghost fy-btn--icon" aria-label="Close" @click=${() => this._close()}>${icon(icons.close)}</button>
        </div>
        <div class="fy-dialog__body">
          <p class="fy-help" style="margin: 0">
            Replace ${one ? "it" : "a file"} with the new content, or keep both and give the upload a new name.
            Replaced content cannot be restored.
          </p>
          ${one ? null : html`
            <div class="fy-row">
              <span class="fy-muted" style="flex: 1">For all files:</span>
              <button type="button" class="fy-btn fy-btn--ghost fy-btn--sm" @click=${() => this._setAll("keep")}>Keep all</button>
              <button type="button" class="fy-btn fy-btn--ghost fy-btn--sm" @click=${() => this._setAll("replace")}>Replace all</button>
            </div>
            <table class="fy-files" style="display: block; max-height: 240px; overflow: auto">
              <tbody>
                ${names.map((name, i) => html`
                  <tr>
                    <td class="fy-name" style="width: 100%; ${i === names.length - 1 ? "border-bottom: none" : ""}"><span>${icon(fileTypeIcon(name))}<span style="overflow-wrap: anywhere">${name}</span></span></td>
                    <td style=${i === names.length - 1 ? "border-bottom: none" : ""}>
                      <select class="fy-input" style="width: 140px" aria-label="What to do with ${name}"
                        .value=${this._choices.get(name)} @change=${e => this._set(name, e.target.value)}>
                        <option value="keep">Keep both</option>
                        <option value="replace">Replace</option>
                      </select>
                    </td>
                  </tr>`)}
              </tbody>
            </table>`}
        </div>
        <div class="fy-dialog__foot">
          <button type="button" class="fy-btn fy-btn--ghost" @click=${() => this._close()}>Cancel</button>
          ${one
            ? html`
              <button type="button" class="fy-btn fy-btn--secondary" autofocus @click=${() => this._close("keep")}>Keep both</button>
              <button type="button" class="fy-btn fy-btn--primary" @click=${() => this._close("replace")}>Replace</button>`
            : html`<button type="button" class="fy-btn fy-btn--primary" autofocus @click=${() => this._close("chosen")}>Upload</button>`}
        </div>
      </dialog>`;
  }
}

customElements.define("fily-replace-dialog", ReplaceDialog);
