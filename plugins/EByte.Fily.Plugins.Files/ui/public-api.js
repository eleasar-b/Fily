// Calls to the public API of share links below /api/ebyte.fily.files/public/{token}, without sign-in.

/** The API of one share link. */
export function publicApi(token) {
  const base = `/api/ebyte.fily.files/public/${encodeURIComponent(token)}`;
  return {
    /** The shared node and whether the password is needed: { node, sharedBy, expires, locked }. */
    getShare() {
      return window.fily.request(base);
    },

    /** Checks the password; the right one lets the browser open the link for some hours. */
    unlock(password) {
      return window.fily.request(`${base}/unlock`, {
        method: "POST",
        body: { password },
      });
    },

    /** A folder in the link: { path, children }. */
    getFolder(folderId) {
      return window.fily.request(`${base}/folders/${folderId}`);
    },

    contentUrl(fileId) {
      return `${base}/files/${fileId}/content`;
    },

    thumbnailUrl(fileId) {
      return `${base}/files/${fileId}/thumbnail`;
    },

    /** One ZIP archive of folders and files in the link. */
    zipUrl(nodeIds) {
      return `${base}/zip?${nodeIds.map(id => `ids=${id}`).join("&")}`;
    },
  };
}
