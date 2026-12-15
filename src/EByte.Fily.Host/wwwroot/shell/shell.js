// The Fily shell. It owns the frame (brand, navigation, main area) and the look; plug-in frontends
// register into it through window.fily and render inside the main area. See README "Web UI".

import { registerSearchProvider } from "./search.js";

const navigationEntries = [];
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
    navigationEntries.push(entry);
  },

  /**
   * Adds a source of results for the search field in the top bar.
   * @param {(text: string, signal: AbortSignal) => Promise<Array<{ label: string, detail?: string, icon?: string, href: string, download?: string }>>} provider
   *   Returns what matches the text, best first. href: the path to open, or the file to download when
   *   download (a file name) is set. detail: one line below the label, such as where it is. icon: SVG path data (24x24).
   */
  registerSearchProvider,

  /** Moves to another path of the web UI without reloading the page. */
  navigate(path) {
    history.pushState(null, "", path);
    render();
  },
});

function render() {
  const path = location.pathname;
  const current = navigationEntries.find(e => path === e.path || path.startsWith(e.path + "/"));
  if (!current) {
    if (navigationEntries.length > 0) {
      history.replaceState(null, "", navigationEntries[0].path);
      render();
    }
    return;
  }

  const link = entry => {
    const a = document.createElement("a");
    a.href = entry.path;
    a.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="${entry.icon ?? ""}"/></svg>`;
    a.append(entry.label);
    if (entry === current) {
      a.setAttribute("aria-current", "page");
    }
    return a;
  };
  const admin = navigationEntries.filter(e => e.section === "Administration");
  const label = document.createElement("div");
  label.className = "fy-shell__navlabel";
  label.textContent = "Administration";
  nav.replaceChildren(
    ...navigationEntries.filter(e => !admin.includes(e)).map(link),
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
  window.fily.navigate(link.pathname);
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

// The shell's own administration page first, so it leads that section of the navigation.
if (user.isAdmin) {
  await import("/shell/admin-users.js");
}
// Load every plug-in frontend; one that fails must not take the others down.
const apps = await (await fetch("/api/shell/apps")).json();
await Promise.all(apps.map(app => import(app.entry).catch(error => console.error(`Plug-in ${app.key}: ${error}`))));
render();
