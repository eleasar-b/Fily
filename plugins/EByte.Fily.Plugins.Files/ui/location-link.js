import { html } from "lit";

/**
 * Where a file or folder is, linked to its folder when the person may open it. item has folderId,
 * location (readable folders, "a/b") and ownerId; an empty location is the top of a space.
 */
export function locationLink(item) {
  const own = item.ownerId === window.fily.user.id;
  const text = item.location ? (own ? `My files/${item.location}` : item.location) : (own ? "My files" : "Shared with me");
  return item.folderId
    ? html`<a class="fy-truncate" href="/files/${item.folderId}" style="color: inherit" title=${text}>${text}</a>`
    : html`<span class="fy-truncate fy-muted" title=${text}>${text}</span>`;
}
