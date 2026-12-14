import { LitElement, html } from "lit";
import { getLink, removeLink, setLink } from "./api.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/** A date input's value (yyyy-mm-dd, local) for a time. */
function toDateValue(time) {
  const date = new Date(time);
  return [date.getFullYear(), date.getMonth() + 1, date.getDate()].map(n => String(n).padStart(2, "0")).join("-");
}

/** The end of a date input's day, local time: a link that expires "on" a day works through that day. */
function endOfDay(dateValue) {
  const [year, month, day] = dateValue.split("-").map(Number);
  return new Date(year, month - 1, day, 23, 59, 59, 999).toISOString();
}

/**
 * The share dialog: creates a public link to a folder or file, with an optional password and expiry
 * date, shows and copies it, changes its settings and removes it. Open it with show(node); it fires
 * "changed" when a link is created or removed.
 */
class ShareDialog extends LitElement {
  static properties = {
    _node: { state: true },
    _link: { state: true },
    _loaded: { state: true },
    _passwordRequired: { state: true },
    _expires: { state: true },
    _copied: { state: true },
    _error: { state: true },
  };

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  async show(node) {
    [this._node, this._link, this._loaded, this._copied, this._error] = [node, null, false, false, null];
    this._applySettings(null);
    await this.updateComplete;
    this.renderRoot.querySelector("dialog").showModal();
    try {
      this._link = await getLink(node.id);
      this._applySettings(this._link);
    } catch (error) {
      this._error = error.message;
    }
    this._loaded = true;
  }

  _applySettings(link) {
    this._passwordRequired = link?.hasPassword ?? false;
    this._expires = link?.expires ? toDateValue(link.expires) : null;
    const password = this.renderRoot?.querySelector("input[name=password]");
    if (password) {
      password.value = "";
    }
  }

  get _url() {
    return this._link ? location.origin + this._link.path : "";
  }

  async _save(e) {
    e.preventDefault();
    const password = this.renderRoot.querySelector("input[name=password]")?.value || null;
    const created = !this._link;
    try {
      this._link = await setLink(this._node.id, {
        expires: this._expires ? endOfDay(this._expires) : null,
        passwordRequired: this._passwordRequired,
        password: this._passwordRequired ? password : null,
      });
      this._applySettings(this._link);
      this._error = null;
      if (created) {
        this.dispatchEvent(new CustomEvent("changed"));
      }
    } catch (error) {
      this._error = error.message;
    }
  }

  async _remove() {
    try {
      await removeLink(this._node.id);
      this._link = null;
      this._applySettings(null);
      this._error = null;
      this.dispatchEvent(new CustomEvent("changed"));
    } catch (error) {
      this._error = error.message;
    }
  }

  async _copy() {
    const input = this.renderRoot.querySelector("input[name=url]");
    input.select();
    try {
      await navigator.clipboard.writeText(this._url);
      this._copied = true;
    } catch {
      // Without clipboard access the selected text is ready for Ctrl+C.
    }
  }

  _close() {
    this.renderRoot.querySelector("dialog").close();
  }

  render() {
    const what = this._node?.kind === "File" ? "this file" : "this folder and everything in it";
    const today = toDateValue(Date.now());
    return html`
      <dialog class="fy fy-dialog" style="width: 520px; padding: 0" aria-labelledby="title">
        <form @submit=${this._save}>
          <div class="fy-dialog__head">
            <h2 class="fy-dialog__title" id="title">Share “${this._node?.name ?? ""}”</h2>
            <button type="button" class="fy-btn fy-btn--ghost fy-btn--icon" aria-label="Close" @click=${this._close}>${icon(icons.close)}</button>
          </div>
          <div class="fy-dialog__body">
            ${this._link ? html`
              <div class="fy-field">
                <span class="fy-label">Link</span>
                <div class="fy-row" style="flex-wrap: nowrap">
                  <input class="fy-input fy-input--mono" name="url" readonly .value=${this._url} aria-label="Share link">
                  <button type="button" class="fy-btn fy-btn--secondary" @click=${this._copy}>${icon(icons.copy)}${this._copied ? "Copied" : "Copy"}</button>
                </div>
                <span class="fy-help">Anyone with the link can view and download ${what}.</span>
              </div>` : html`
              <p class="fy-help" style="margin: 0">Create a link that anyone can use to view and download ${what}, without signing in.</p>`}
            <label class="fy-switch">
              <span><span class="fy-label">Password</span><br><span class="fy-help">Ask for a password before opening.</span></span>
              <input type="checkbox" class="fy-toggle" .checked=${this._passwordRequired} @change=${e => { this._passwordRequired = e.target.checked; }}>
            </label>
            ${this._passwordRequired ? html`
              <label class="fy-field">
                <span class="fy-label">${this._link?.hasPassword ? "New password" : "Password"}</span>
                <input class="fy-input" type="password" name="password" autocomplete="new-password" maxlength="256"
                  ?required=${!this._link?.hasPassword} placeholder=${this._link?.hasPassword ? "Leave empty to keep the current one" : ""}>
              </label>` : null}
            <label class="fy-switch">
              <span><span class="fy-label">Expiry date</span><br><span class="fy-help">The link stops working after this date.</span></span>
              <input type="checkbox" class="fy-toggle" .checked=${this._expires !== null}
                @change=${e => { this._expires = e.target.checked ? toDateValue(Date.now() + 7 * 24 * 60 * 60 * 1000) : null; }}>
            </label>
            ${this._expires !== null ? html`
              <label class="fy-field">
                <span class="fy-label">Expires on</span>
                <input class="fy-input" type="date" required min=${today} .value=${this._expires} @input=${e => { this._expires = e.target.value; }}>
              </label>` : null}
            ${this._error ? html`<p class="fy-help" style="color: var(--danger); margin: 0" role="alert">${this._error}</p>` : null}
          </div>
          <div class="fy-dialog__foot">
            ${this._link ? html`<button type="button" class="fy-btn fy-btn--danger" style="margin-right: auto" @click=${this._remove}>Remove link</button>` : null}
            <button type="button" class="fy-btn fy-btn--ghost" @click=${this._close}>Close</button>
            <button class="fy-btn fy-btn--primary" ?disabled=${!this._loaded}>${this._link ? "Save" : html`${icon(icons.link)}Create link`}</button>
          </div>
        </form>
      </dialog>`;
  }
}

customElements.define("fily-share-dialog", ShareDialog);
