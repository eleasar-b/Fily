// The Fily shell. It owns the frame (brand, navigation, main area) and the look; plug-in frontends
// register into it through window.fily and render inside the main area. See README "Web UI".

import { icon } from "./icon.js";
import "./search.js";

const navigationEntries = [];
// The plug-in frontends whose plug-in is loaded now; only their navigation entries show.
let activeApps = new Set();
// The plug-in whose module runs right now: what it registers belongs to it.
let loadingApp = null;
const importedApps = new Set();
const nav = document.getElementById("nav");
const main = document.getElementById("main");

// Follow the system's light or dark setting; tokens.css has both.
const darkQuery = matchMedia("(prefers-color-scheme: dark)");
const applyTheme = () => document.documentElement.setAttribute("data-theme", darkQuery.matches ? "dark" : "light");
darkQuery.addEventListener("change", applyTheme);
applyTheme();

// The design system's classes as a stylesheet that plug-ins adopt in their shadow roots.
const styles = new CSSStyleSheet();
const [css, meResponse] = await Promise.all([
  fetch("/shell/fily.css").then(response => response.text()),
  fetch("/api/me"),
]);
styles.replaceSync(css);
if (!meResponse.ok) {
  // A disabled account gets 403 with a sentence that says so.
  main.textContent = meResponse.status === 403 ? await meResponse.text() : `Fily could not load your account (${meResponse.status}).`;
  throw new Error(main.textContent);
}
const user = await meResponse.json();

document.getElementById("user-name").textContent = user.name;
document.getElementById("user-initials").textContent = user.name.split(/\s+/).map(part => part[0]).join("").slice(0, 2).toUpperCase();

window.fily = Object.freeze({
  /** The design system's fy-* classes; add it to a shadow root's adoptedStyleSheets. */
  styles,

  /** The signed-in person: { id, subject, name, email, isAdmin }. */
  user: Object.freeze(user),

  /**
   * Adds an entry to the navigation.
   * @param {{ path: string, label: string, icon?: string, element: string, section?: "Administration" }} entry
   *   path: the URL path the app owns, such as "/files"; element: the custom element to render;
   *   it gets the rest of the path in its "route" property. icon: SVG path data (24x24).
   *   section: "Administration" puts the entry below the apps, under that heading.
   */
  registerNavigation(entry) {
    navigationEntries.push({ ...entry, app: loadingApp });
  },

  /** Moves to another path of the web UI without reloading the page. */
  navigate(path) {
    history.pushState(null, "", path);
    render();
  },
});

function render() {
  const path = location.pathname;
  const visibleEntries = navigationEntries.filter(e => e.app === null || activeApps.has(e.app));
  const current = visibleEntries.find(e => path === e.path || path.startsWith(e.path + "/"));
  if (!current) {
    if (visibleEntries.length > 0) {
      history.replaceState(null, "", visibleEntries[0].path);
      render();
    }
    return;
  }

  const link = entry => {
    const a = document.createElement("a");
    a.href = entry.path;
    a.append(icon(entry.icon), entry.label);
    if (entry === current) {
      a.setAttribute("aria-current", "page");
    }
    return a;
  };
  const admin = visibleEntries.filter(e => e.section === "Administration");
  const label = document.createElement("div");
  label.className = "fy-shell__navlabel";
  label.textContent = "Administration";
  nav.replaceChildren(
    ...visibleEntries.filter(e => !admin.includes(e)).map(link),
    ...(admin.length > 0 ? [label, ...admin.map(link)] : []));

  let element = main.firstElementChild;
  if (element?.localName !== current.element) {
    element = document.createElement(current.element);
    main.replaceChildren(element);
  }
  element.route = path.slice(current.path.length);
}

// Links inside the shell and inside plug-ins (also in shadow roots) stay in the page.
document.addEventListener("click", e => {
  const link = e.composedPath().find(n => n instanceof HTMLAnchorElement);
  if (!link || link.origin !== location.origin || link.hasAttribute("download") || link.target
      || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey
      || link.pathname.startsWith("/api/") || link.pathname.startsWith("/apps/")) {
    return;
  }
  e.preventDefault();
  window.fily.navigate(link.pathname + link.search);
});
addEventListener("popstate", render);

// The heartbeat lets the host check the session with the identity provider in the background, not
// in a request the person waits for. A 401 means the session ended: reload, to go through sign-in.
// Only while the tab is visible: a forgotten tab must not keep the session alive past its idle time.
setInterval(async () => {
  if (document.hidden) {
    return;
  }
  const response = await fetch("/api/session/heartbeat").catch(() => null);
  if (response?.status === 401) {
    location.reload();
  }
}, 5 * 60 * 1000);

// The shell's own administration pages first, so they lead that section of the navigation.
if (user.isAdmin) {
  await import("/shell/admin-users.js");
  await import("/shell/admin-plugins.js");
}
// Loads the frontends of the plug-ins that are loaded now and hides those of unloaded ones. A browser
// cannot forget a module, so an app that comes back shows the entries it registered the first time.
async function refreshApps() {
  const response = await fetch("/api/shell/apps").catch(() => null);
  if (!response?.ok) {
    return;
  }
  const apps = await response.json();
  // One after another, so every entry is put down to the app that registered it.
  for (const app of apps.filter(a => !importedApps.has(a.key))) {
    importedApps.add(app.key);
    loadingApp = app.key;
    try {
      await import(app.entry);
    } catch (error) {
      // One that fails must not take the others down.
      console.error(`Plug-in ${app.key}: ${error}`);
    } finally {
      loadingApp = null;
    }
  }
  activeApps = new Set(apps.map(a => a.key));
  render();
}

await refreshApps();
// Plug-ins are loaded and unloaded while Fily runs: on the plug-ins page, and in other tabs or by others.
addEventListener("fily:apps-changed", refreshApps);
document.addEventListener("visibilitychange", () => {
  if (!document.hidden) {
    refreshApps();
  }
});
