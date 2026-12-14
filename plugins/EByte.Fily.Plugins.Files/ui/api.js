// Calls to the Files plug-in's API below /api/files.

async function request(path, init) {
  const response = await fetch(`/api/files${path}`, init);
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

/** The folder and its parents up to the root, root first. */
// shortcut: one request per level, replace with a path endpoint (recursive CTE) when folders get deep.
export async function getPath(folder) {
  const path = [folder];
  while (path[0].parentId) {
    path.unshift(await getFolder(path[0].parentId));
  }
  return path;
}
