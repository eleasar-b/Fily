import "./files-app.js";
import "./shared-app.js";
import "./share-links-app.js";
import "./recent-app.js";
import "./trash-app.js";
import { icons } from "./icons.js";

window.fily.registerNavigation({ path: "/files", label: "My files", icon: icons.folder, element: "fily-files-app" });
window.fily.registerNavigation({ path: "/shared", label: "Shared with me", icon: icons.people, element: "fily-shared-app" });
window.fily.registerNavigation({ path: "/links", label: "Share links", icon: icons.link, element: "fily-share-links-app" });
window.fily.registerNavigation({ path: "/recent", label: "Recent", icon: icons.clock, element: "fily-recent-app" });
window.fily.registerNavigation({ path: "/trash", label: "Trash", icon: icons.trash, element: "fily-trash-app" });
