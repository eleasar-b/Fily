import { html } from "lit";
import { fileTypeIcon } from "./file-types.js";
import { icon } from "./svg-icon.js";

/**
 * The icon in front of a file's name, in a 24 px box that folder icons share: the thumbnail when the
 * server says the file can have one, the file type's icon otherwise and when the thumbnail fails. The modified
 * time in the URL makes new content load a new thumbnail.
 */
export function fileIcon(file, thumbnailUrl) {
  if (!file.hasThumbnail) {
    return html`<span class="fy-thumb">${icon(fileTypeIcon(file.name))}</span>`;
  }
  // Inline styles: the name cell's CSS would win over the hidden attribute. Lit reuses the img for new
  // content, so a load after an error shows it again.
  return html`<span class="fy-thumb"><img alt="" loading="lazy" src="${thumbnailUrl(file.id)}?v=${encodeURIComponent(file.modified ?? "")}"
    @load=${e => { e.target.style.display = ""; e.target.nextElementSibling.style.display = "none"; }}
    @error=${e => { e.target.style.display = "none"; e.target.nextElementSibling.style.display = ""; }}><span style="display: none">${icon(fileTypeIcon(file.name))}</span></span>`;
}
