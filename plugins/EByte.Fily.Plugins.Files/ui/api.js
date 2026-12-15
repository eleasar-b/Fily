// Calls to the Files plug-in's API below /api/ebyte.fily.files.

async function request(path, options) {
  return window.fily.request(path.startsWith("/api/") ? path : `/api/ebyte.fily.files${path}`, options);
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
    body: { name },
  });
}

/** Renames a folder or file, moves it into another folder, or both: { parentId?, name? }. */
export function moveNode(nodeId, change) {
  return request(`/${nodeId}`, {
    method: "PATCH",
    body: change,
  });
}

/** Copies a folder or file into a folder; returns the copy. */
export function copyNode(nodeId, parentId) {
  return request(`/${nodeId}/copy`, {
    method: "POST",
    body: { parentId },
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
  return `/api/ebyte.fily.files/${fileId}/content`;
}

export function thumbnailUrl(fileId) {
  return `/api/ebyte.fily.files/${fileId}/thumbnail`;
}

/** One ZIP archive of folders and files, streamed by the server. */
export function zipUrl(nodeIds) {
  return `/api/ebyte.fily.files/zip?${nodeIds.map(id => `ids=${id}`).join("&")}`;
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
    body: { principalKind, principalId, accessLevel },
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
    body: settings,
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
