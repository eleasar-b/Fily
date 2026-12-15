import { LitElement, html } from "lit";
import { Upload } from "tus-js-client";
import { formatSize, formatTimeLeft } from "./format.js";
import { icons } from "./icons.js";
import { fileTypeIcon } from "./file-types.js";
import { icon } from "./svg-icon.js";

// Parts small enough for proxies and the server's request size limit; a cut part is resumed.
const ChunkSize = 16 * 1024 * 1024;

/** The ApiError for a failed tus request; without a code if the answer is not from Fily's own code. */
function toApiError(error) {
  let problem;
  try {
    problem = JSON.parse(error.originalResponse.getBody());
  } catch {
    // No answer at all, or the tus protocol's plain text.
  }
  return new window.fily.ApiError(error.originalResponse?.getStatus() ?? null, problem);
}

/** Whether Fily refused the request for a reason that trying again does not change, such as a full quota. */
function isRefused(error) {
  const { code } = toApiError(error);
  return Boolean(code) && code !== "fily.unexpected" && code !== "fily.offline";
}

/**
 * Resumable uploads with tus. An upload that stopped (closed tab, lost network, restarted pod)
 * continues where it left off when the same file is picked again; tus-js-client remembers the
 * upload URL in local storage.
 * Shown as a panel floating over the bottom right corner, so it never pushes the file list away.
 * Fires "uploaded" when a file is complete.
 */
class UploadList extends LitElement {
  static properties = { _items: { state: true }, _hidden: { state: true } };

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
    this._hidden = false;
    for (const file of files) {
      const item = { file, sent: 0, saved: 0, speed: 0, state: "uploading", error: null };
      const replace = replaceIds.get(file.name);
      item.upload = new Upload(file, {
        endpoint: "/api/uploads",
        chunkSize: ChunkSize,
        retryDelays: [0, 1000, 3000, 5000, 10000, 20000],
        metadata: replace ? { filename: file.name, replace } : { filename: file.name, parentId },
        removeFingerprintOnSuccess: true,
        onShouldRetry: error => {
          // tus-js-client's own rule would try every 5xx again, also "quota exceeded" (507).
          const status = error.originalResponse?.getStatus() ?? 0;
          return navigator.onLine && !isRefused(error) && (status < 400 || status >= 500 || status === 409 || status === 423);
        },
        onProgress: sent => { this._progress(item, sent); },
        onChunkComplete: (chunkSize, accepted) => { item.saved = accepted; },
        onError: error => {
          this._fail(item, error);
        },
        onSuccess: () => {
          item.sent = item.saved = file.size;
          item.state = "done";
          this.requestUpdate();
          this.dispatchEvent(new CustomEvent("uploaded"));
        },
      });
      this._items = [...this._items, item];
      void this._start(item);
    }
  }

  /** Records progress and keeps a smoothed speed over steps of at least a second. */
  _progress(item, sent, now = performance.now()) {
    if (item.measuredAt === undefined || sent < item.measuredSent) {
      [item.measuredAt, item.measuredSent] = [now, sent];
    } else if (now - item.measuredAt >= 1000) {
      const speed = ((sent - item.measuredSent) * 1000) / (now - item.measuredAt);
      item.speed = item.speed > 0 ? item.speed * 0.7 + speed * 0.3 : speed;
      [item.measuredAt, item.measuredSent] = [now, sent];
    }
    item.sent = sent;
    this.requestUpdate();
  }

  async _start(item) {
    // Only resume an upload of the same file to the same target; the target is fixed when it is created.
    const { parentId, replace } = item.upload.options.metadata;
    // Without the browser's storage there is nothing to resume, and the upload starts anew.
    const previousUploads = await item.upload.findPreviousUploads().catch(() => []);
    const previous = previousUploads.find(p => p.metadata.parentId === parentId && p.metadata.replace === replace);
    if (previous) {
      item.upload.resumeFromPreviousUpload(previous);
    }
    if (item.state === "uploading") {
      item.upload.start();
    }
  }

  _fail(item, error) {
    const status = error.originalResponse?.getStatus() ?? 0;
    const { message } = toApiError(error);
    if (error.originalRequest?.getMethod() === "POST" && (isRefused(error) || (status >= 400 && status < 500))) {
      // The server refused to create the upload, e.g. because it does not fit into the quota: Resume cannot help.
      item.state = "rejected";
      item.error = message;
    } else {
      item.state = "failed";
      // No response at all: the network or the server went away, and Resume picks up from the last saved part.
      item.error = !navigator.onLine || !error.originalResponse ? "Connection lost" : message;
    }
    this.requestUpdate();
  }

  _pause(item) {
    item.upload.abort();
    item.state = "paused";
    this.requestUpdate();
  }

  _resume(item) {
    item.state = "uploading";
    item.error = null;
    [item.speed, item.measuredAt] = [0, undefined];
    item.upload.start();
    this.requestUpdate();
  }

  async _cancel(item) {
    await item.upload.abort(true).catch(() => {});
    this._items = this._items.filter(i => i !== item);
  }

  _clearFinished() {
    this._items = this._items.filter(i => i.state !== "done");
  }

  _meta(item) {
    const total = formatSize(item.file.size);
    switch (item.state) {
      case "uploading": {
        const speed = item.speed > 0 ? ` · ${formatSize(item.speed)}/s · ${formatTimeLeft((item.file.size - item.sent) / item.speed)}` : "";
        return html`${formatSize(item.sent)} of ${total}${speed}`;
      }
      case "done":
        return html`<span class="fy-upload__state">Uploaded</span> · ${total}`;
      case "rejected":
        return html`<span class="fy-upload__state">${item.error}</span>`;
      default:
        return html`<span class="fy-upload__state">${item.state === "paused" ? "Paused" : item.error}</span> · ${formatSize(item.saved)} of ${total} saved`;
    }
  }

  _actions(item) {
    if (item.state === "done") {
      return null;
    }
    const cancel = html`<button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Cancel ${item.file.name}" title="Cancel"
      @click=${() => this._cancel(item)}>${icon(icons.close)}</button>`;
    if (item.state === "rejected") {
      return html`<button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Remove ${item.file.name}" title="Remove"
        @click=${() => this._cancel(item)}>${icon(icons.close)}</button>`;
    }
    return item.state === "uploading"
      ? html`<button class="fy-btn fy-btn--ghost fy-btn--icon fy-btn--sm" aria-label="Pause ${item.file.name}" title="Pause"
          @click=${() => this._pause(item)}>${icon(icons.pause)}</button>${cancel}`
      : html`<button class="fy-btn fy-btn--secondary fy-btn--sm" @click=${() => this._resume(item)}>${icon(icons.play)}Resume</button>${cancel}`;
  }

  render() {
    if (this._items.length === 0) {
      return null;
    }
    const done = this._items.filter(i => i.state === "done").length;
    return html`
      <section class="fy fy-panel fy-panel--floating" aria-label="Uploads">
        <div class="fy-panel__head">
          <span>Uploads · ${done} of ${this._items.length} done</span>
          <span class="fy-row">
            ${done > 0 ? html`<button class="fy-btn fy-btn--ghost fy-btn--sm" @click=${this._clearFinished}>Clear finished</button>` : null}
            <button class="fy-btn fy-btn--ghost fy-btn--sm" aria-expanded=${!this._hidden}
              @click=${() => { this._hidden = !this._hidden; }}>${this._hidden ? "Show" : "Hide"}</button>
          </span>
        </div>
        <div class="fy-panel__body" ?hidden=${this._hidden}>
          ${this._items.map(item => {
            const percent = item.file.size === 0 ? 100 : Math.floor((item.sent / item.file.size) * 100);
            return html`
              <div class="fy-upload fy-upload--${item.state}">
                ${icon(fileTypeIcon(item.file.name))}
                <span class="fy-upload__name" title=${item.file.name}>${item.file.name}</span>
                <span class="fy-upload__bar" role="progressbar" aria-label=${item.file.name}
                  aria-valuemin="0" aria-valuemax="100" aria-valuenow=${percent}><i style="width: ${percent}%"></i></span>
                <span class="fy-upload__meta">${this._meta(item)}</span>
                <span class="fy-upload__actions">${this._actions(item)}</span>
              </div>`;
          })}
        </div>
      </section>`;
  }
}

customElements.define("fily-upload-list", UploadList);
