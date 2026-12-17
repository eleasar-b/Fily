// Calls to the public API of share links below /api/files/public/{token}, without sign-in.

async function request(path, init) {
  const response = await fetch(path, init);
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    const error = new Error(problem?.detail ?? `${response.status} ${response.statusText}`);
    error.status = response.status;
    throw error;
  }
  return response.status === 204 ? null : response.json();
}

/** The API of one share link. */
export function publicApi(token) {
  const base = `/api/files/public/${encodeURIComponent(token)}`;
  return {
    /** The shared node and whether the password is needed: { node, sharedBy, expires, locked }. */
    getShare() {
      return request(base);
    },

    /** Checks the password; the right one lets the browser open the link for some hours. */
    unlock(password) {
      return request(`${base}/unlock`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ password }),
      });
    },

    /** A folder in the link: { path, children }. */
    getFolder(folderId) {
      return request(`${base}/folders/${folderId}`);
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
