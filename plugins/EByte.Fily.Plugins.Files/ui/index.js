import "./files-app.js";
import "./shared-app.js";
import "./trash-app.js";
import { contentUrl, search } from "./api.js";
import { icons } from "./icons.js";

window.fily.registerNavigation({ path: "/files", label: "Files", icon: icons.folder, element: "fily-files-app" });
window.fily.registerNavigation({ path: "/shared", label: "Shared with me", icon: icons.people, element: "fily-shared-app" });
window.fily.registerNavigation({ path: "/trash", label: "Trash", icon: icons.trash, element: "fily-trash-app" });

// Search results open the folder, or the folder that holds the file; a file shared on its own downloads.
window.fily.registerSearchProvider(async (text, signal) => {
  const items = await search(text, signal);
  return items.map(item => {
    const place = [item.shared ? "Shared with me" : "My files", item.location].filter(Boolean).join("/");
    const parentReadable = !item.shared || item.location !== "";
    return {
      label: item.name,
      detail: place,
      icon: item.kind === "Folder" ? icons.folder : icons.file,
      href: item.kind === "Folder" ? `/files/${item.id}` : parentReadable ? `/files/${item.parentId}` : contentUrl(item.id),
      download: item.kind === "File" && !parentReadable ? item.name : undefined,
    };
  });
});
