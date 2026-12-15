import { LitElement, html } from "lit";
import { Upload } from "tus-js-client";
import { formatSize } from "./format.js";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

// Parts small enough for proxies and the server's request size limit; a cut part is resumed.
const ChunkSize = 16 * 1024 * 1024;

/**
 * Resumable uploads with tus. An upload that stopped (closed tab, lost network, restarted pod)
 * continues where it left off when the same file is picked again; tus-js-client remembers the
 * upload URL in local storage.
 * Fires "uploaded" when a file is complete.
 */
class UploadList extends LitElement {
  static properties = { _items: { state: true } };

  constructor() {
    super();
    this._items = [];
  }

  connectedCallback() {
    super.connectedCallback();
    this.shadowRoot.adoptedStyleSheets = [window.fily.styles];
  }

  /**
   * Starts uploading files into a folder. A file whose name is in replaceIds (name to file id) replaces
   * that file's content instead of becoming a new file.
   */
  add(files, parentId, replaceIds = new Map()) {
    for (const file of files) {
      const item = { file, sent: 0, state: "uploading", error: null };
      const replace = replaceIds.get(file.name);
      item.upload = new Upload(file, {
        endpoint: "/api/uploads",
        chunkSize: ChunkSize,
        retryDelays: [0, 1000, 3000, 5000, 10000, 20000],
        metadata: replace ? { filename: file.name, replace } : { filename: file.name, parentId },
        removeFingerprintOnSuccess: true,
        onProgress: sent => { item.sent = sent; this.requestUpdate(); },
        onError: error => { item.state = "failed"; item.error = error.message; this.requestUpdate(); },
        onSuccess: () => {
          item.sent = file.size;
          item.state = "done";
          this.requestUpdate();
          this.dispatchEvent(new CustomEvent("uploaded"));
        },
      });
      this._items = [...this._items, item];
      this._start(item);
    }
  }

  async _start(item) {
    // Only resume an upload of the same file to the same target; the target is fixed when it is created.
    const { parentId, replace } = item.upload.options.metadata;
    const previous = (await item.upload.findPreviousUploads()).find(p => p.metadata.parentId === parentId && p.metadata.replace === replace);
    if (previous) {
      item.upload.resumeFromPreviousUpload(previous);
    }
    if (item.state === "uploading") {
      item.upload.start();
    }
  }

  _pause(item) {
    item.upload.abort();
    item.state = "paused";
    this.requestUpdate();
  }

  _resume(item) {
    item.state = "uploading";
    item.error = null;
    item.upload.start();
    this.requestUpdate();
  }

  async _cancel(item) {
    if (item.state !== "done") {
      await item.upload.abort(true).catch(() => {});
    }
    this._items = this._items.filter(i => i !== item);
  }

  render() {
    if (this._items.length === 0) {
      return null;
    }
    const running = this._items.filter(i => i.state === "uploading").length;
    const waiting = this._items.filter(i => i.state === "paused" || i.state === "failed").length;
    return html`
      <section class="fy fy-panel" aria-label="Uploads">
        <div class="fy-panel__head">
          <span>Uploads</span>
          <span class="fy-muted" style="font-weight: 400">${running > 0 ? `${running} running` : waiting > 0 ? `${waiting} not finished` : "All done"}</span>
        </div>
        ${this._items.map(item => {
          const percent = item.file.size === 0 ? 100 : Math.floor((item.sent / item.file.size) * 100);
          const stateText = { uploading: `${percent} %`, paused: "Paused", failed: `Failed: ${item.error}`, done: "Done" }[item.state];
          return html`
            <div class="fy-upload fy-upload--${item.state}">
              ${icon(icons.file)}
              <span class="fy-upload__name" title=${item.file.name}>${item.file.name}</span>
              <span class="fy-upload__bar" role="progressbar" aria-label=${item.file.name}
                aria-valuemin="0" aria-valuemax="100" aria-valuenow=${percent}><i style="width: ${percent}%"></i></span>
              <span class="fy-upload__meta">${formatSize(item.sent)} of ${formatSize(item.file.size)} · <span class="fy-upload__state">${stateText}</span></span>
              <span class="fy-upload__actions">
                ${item.state === "uploading"
                  ? html`<button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Pause" @click=${() => this._pause(item)}>${icon(icons.pause)}</button>`
                  : null}
                ${item.state === "paused" || item.state === "failed"
                  ? html`<button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Resume" @click=${() => this._resume(item)}>${icon(icons.play)}</button>`
                  : null}
                <button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label=${item.state === "done" ? "Remove from list" : "Cancel"}
                  @click=${() => this._cancel(item)}>${icon(icons.close)}</button>
              </span>
            </div>`;
        })}
      </section>`;
  }
}

customElements.define("fily-upload-list", UploadList);
