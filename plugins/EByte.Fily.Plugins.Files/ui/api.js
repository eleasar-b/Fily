// Calls to the Files plug-in's API below /api/files.

async function request(path, init) {
  const response = await fetch(path.startsWith("/api/") ? path : `/api/files${path}`, init);
  if (response.status === 401) {
    // The session ended; reloading sends the browser through sign-in and back here.
    location.reload();
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? `${response.status} ${response.statusText}`);
  }
  return response.json();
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

export function contentUrl(fileId) {
  return `/api/files/${fileId}/content`;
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
