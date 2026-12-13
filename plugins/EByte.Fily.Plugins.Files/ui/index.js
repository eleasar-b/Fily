import "./files-app.js";
import { icons } from "./icons.js";

window.fily.registerNavigation({ path: "/files", label: "Files", icon: icons.folder, element: "fily-files-app" });
