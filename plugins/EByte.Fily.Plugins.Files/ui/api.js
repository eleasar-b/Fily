// Calls to the Files plug-in's API below /api/files.

async function request(path, init) {
  const response = await fetch(path.startsWith("/api/") ? path : `/api/files${path}`, init);
  if (response.status === 401) {
    // The session ended; reloading sends the browser through sign-in and back here.
    location.reload();
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw Object.assign(new Error(problem?.detail ?? `${response.status} ${response.statusText}`), { status: response.status });
  }
  if (init?.method) {
    // Most changes (copy, delete, restore, purge) change the storage the shell shows; the others cost one extra request.
    dispatchEvent(new Event("fily:storage-changed"));
  }
  return response.status === 204 ? null : response.json();
}

export function getRoot() {
  return request("/folders/root");
}

export function getFolder(folderId) {
  return request(`/folders/${folderId}`);
}

export function getChildren(folderId) {
  return request(`/folders/${folderId}/children`);
}

export function createFolder(parentId, name) {
  return request(`/folders/${parentId}/children`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ name }),
  });
}

/** Renames a folder or file, moves it into another folder, or both: { parentId?, name? }. */
export function moveNode(nodeId, change) {
  return request(`/${nodeId}`, {
    method: "PATCH",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(change),
  });
}

/** Copies a folder or file into a folder; returns the copy. */
export function copyNode(nodeId, parentId) {
  return request(`/${nodeId}/copy`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ parentId }),
  });
}

/** Moves a folder or file to the trash. */
export function deleteNode(nodeId) {
  return request(`/${nodeId}`, { method: "DELETE" });
}

/** What is in the trash: [{ id, kind, name, size, location, ownerId, trashed }], most recent first. */
export function getTrash() {
  return request("/trash");
}

/** How long the trash keeps what is in it: { days }. */
export function getTrashRetention() {
  return request("/trash/retention");
}

export function restoreNode(nodeId) {
  return request(`/trash/${nodeId}/restore`, { method: "POST" });
}

/** Removes a folder or file in the trash for good. */
export function removeFromTrash(nodeId) {
  return request(`/trash/${nodeId}`, { method: "DELETE" });
}

/** Removes everything in the trash for good. */
export function emptyTrash() {
  return request("/trash", { method: "DELETE" });
}

export function contentUrl(fileId) {
  return `/api/files/${fileId}/content`;
}

export function thumbnailUrl(fileId) {
  return `/api/files/${fileId}/thumbnail`;
}

/** One ZIP archive of folders and files, streamed by the server. */
export function zipUrl(nodeIds) {
  return `/api/files/zip?${nodeIds.map(id => `ids=${id}`).join("&")}`;
}

/** The folder and the folders above it that the person may read, highest first. */
export function getPath(folderId) {
  return request(`/folders/${folderId}/path`);
}

/** The folders and files others have given the person access to. */
export function getShared() {
  return request("/shared");
}

/** Who has access to a folder or file: { owner, entries }. */
export function getAccess(nodeId) {
  return request(`/${nodeId}/access`);
}

export function setAccess(nodeId, principalKind, principalId, accessLevel) {
  return request(`/${nodeId}/access`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ principalKind, principalId, accessLevel }),
  });
}

export function removeAccess(nodeId, principalKind, principalId) {
  const query = new URLSearchParams({ principalKind, principalId });
  return request(`/${nodeId}/access?${query}`, { method: "DELETE" });
}

/** People and groups whose name contains the query: [{ kind, id, name, email }]. */
export function searchDirectory(query) {
  return request(`/api/directory?${new URLSearchParams({ query })}`);
}

/** A folder's or file's share link: { nodeId, path, created, expires, hasPassword }, or null if it has none. */
export function getLink(nodeId) {
  return request(`/${nodeId}/link`);
}

/**
 * Creates a share link or changes its settings; its URL stays.
 * @param {{ expires: string | null, passwordRequired: boolean, password: string | null }} settings
 *   password: null keeps the current one.
 */
export function setLink(nodeId, settings) {
  return request(`/${nodeId}/link`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(settings),
  });
}

export function removeLink(nodeId) {
  return request(`/${nodeId}/link`, { method: "DELETE" });
}

/** The share links the person created: [{ nodeId, kind, name, ownerId, folderId, location, path, created, expires, hasPassword }], newest first. */
export function getMyLinks() {
  return request("/links");
}

/** The files the person may read, most recently changed first: [{ id, name, size, modified, ownerId, folderId, location }]. */
export function getRecent() {
  return request("/recent");
}
