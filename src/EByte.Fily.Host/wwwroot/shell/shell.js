// The Fily shell. It owns the frame (brand, navigation, main area) and the look; plug-in frontends
// register into it through window.fily and render inside the main area. See README "Web UI".

import { refreshAccount, showAccount } from "./account.js";
import { ApiError } from "./api-error.js";
import { connect } from "./events.js";
import { icon } from "./icon.js";
import { request } from "./request.js";
import "./my-account.js";
import "./search.js";
import "./theme-switch.js";
import { toast } from "./toasts.js";

const navigationEntries = [];
const topBarItems = [];
// The plug-in frontends whose plug-in is loaded now; only their navigation entries show.
let activeApps = new Set();
// The plug-in whose module runs right now: what it registers belongs to it.
let loadingApp = null;
const importedApps = new Set();
const nav = document.getElementById("nav");
// Tells screen readers about short confirmations such as "Copied".
// Pinned to the top: at its natural place below the full-height shell it would make the page scroll by a pixel.
const announcer = Object.assign(document.createElement("div"), { role: "status", style: "position: absolute; top: 0; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%)" });
document.body.append(announcer);
const checkPath = "M5 12.5l4.5 4.5L19 7.5";
const copiedButtons = new WeakMap();
const main = document.getElementById("main");

// Without the account there is no shell, for example when it is disabled; the server's sentence says so.
function showLoadError(error) {
  main.textContent = error.message;
  throw error;
}

// The design system's classes as a stylesheet that plug-ins adopt in their shadow roots.
const styles = new CSSStyleSheet();
const [css, user] = await Promise.all([
  fetch("/shell/fily.css").then(response => response.text()),
  request("/api/me").catch(showLoadError),
]);
styles.replaceSync(css);

showAccount(user);
// My account belongs to the shell; it opens from the account menu, not from the navigation.
navigationEntries.push({ path: "/account", label: "My account", element: "fily-my-account", app: null, hidden: true });

// The Clipboard API exists only on HTTPS and localhost; Fily also runs on plain HTTP in a home network.
// The helper field goes next to the button: outside an open modal dialog it could not be selected.
function copyWithoutClipboardApi(text, button) {
  const textArea = Object.assign(document.createElement("textarea"), { value: text, readOnly: true, style: "position: fixed; opacity: 0" });
  (button?.parentElement ?? document.body).append(textArea);
  textArea.select();
  const copied = document.execCommand("copy");
  textArea.remove();
  button?.focus();
  if (!copied) {
    throw new Error("The browser did not allow copying.");
  }
}

window.fily = Object.freeze({
  /** The design system's fy-* classes; add it to a shadow root's adoptedStyleSheets. */
  styles,

  /** The signed-in person as the page loaded: { id, name, email, isAdmin, groups, ... }, see GET /api/me. */
  user: Object.freeze(user),

  /** Calls Fily's API: JSON in, JSON out, an ApiError when it fails; see request.js. */
  request,

  /** What request throws; build one for an answer that came another way, see api-error.js. */
  ApiError,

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

  /**
   * Adds a custom element to the top bar, left of the theme button; it shows while the plug-in is loaded.
   * @param {{ element: string }} item element: the custom element's name.
   */
  registerTopBarItem({ element }) {
    topBarItems.push({ node: document.createElement(element), app: loadingApp });
  },

  /**
   * Copies text to the clipboard and shows it on the button that did it: the button turns green
   * and its icon becomes a check for a moment, and screen readers hear "Copied".
   * @param {string} text The text to copy.
   * @param {HTMLElement} [button] The copy button; its first SVG path becomes the check.
   * @returns {Promise<void>} Rejects when the browser does not allow the copy.
   */
  async copy(text, button) {
    if (navigator.clipboard) {
      await navigator.clipboard.writeText(text);
    } else {
      copyWithoutClipboardApi(text, button);
    }
    announcer.textContent = "";
    announcer.textContent = "Copied";
    if (!button) {
      return;
    }
    const path = button.querySelector("svg path");
    const previous = copiedButtons.get(button);
    if (previous) {
      clearTimeout(previous.timer);
    }
    const original = previous?.original ?? path?.getAttribute("d");
    // Drop and set the attribute again so the animation runs on every click.
    button.removeAttribute("data-copied");
    void button.offsetWidth;
    button.setAttribute("data-copied", "");
    path?.setAttribute("d", checkPath);
    const timer = setTimeout(() => {
      button.removeAttribute("data-copied");
      path?.setAttribute("d", original);
      copiedButtons.delete(button);
    }, 1500);
    copiedButtons.set(button, { timer, original });
  },

  /**
   * Shows a short message in the bottom left corner, for the result of an action that the page itself does not show:
   * toast("3 items copied") or toast("The link could not be removed.", { kind: "error" }).
   */
  toast,

  /** Moves to another path of the web UI without reloading the page. */
  navigate(path) {
    history.pushState(null, "", path);
    render();
  },
});

function renderTopBar() {
  for (const { node, app } of topBarItems) {
    if (!activeApps.has(app)) {
      node.remove();
    } else if (!node.isConnected) {
      document.getElementById("theme").before(node);
    }
  }
}

function render() {
  const path = location.pathname;
  const visibleEntries = navigationEntries.filter(e => e.app === null || activeApps.has(e.app));
  const current = visibleEntries.find(e => path === e.path || path.startsWith(e.path + "/"));
  if (!current) {
    const first = visibleEntries.find(e => !e.hidden);
    if (first) {
      history.replaceState(null, "", first.path);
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
  const listed = visibleEntries.filter(e => !e.hidden);
  const admin = listed.filter(e => e.section === "Administration");
  const label = document.createElement("div");
  label.className = "fy-shell__navlabel";
  label.textContent = "Administration";
  nav.replaceChildren(
    ...listed.filter(e => !admin.includes(e)).map(link),
    ...(admin.length > 0 ? [label, ...admin.map(link)] : []));

  let element = main.firstElementChild;
  if (element?.localName !== current.element) {
    element = document.createElement(current.element);
    main.replaceChildren(element);
  }
  element.route = path.slice(current.path.length);
  // Changes arrive as events; this catches up when a proxy lets no events through.
  void refreshAccount();
}

// Links inside the shell and inside plug-ins (also in shadow roots) stay in the page.
document.addEventListener("click", e => {
  const link = e.composedPath().find(n => n instanceof HTMLAnchorElement);
  if (e.defaultPrevented || !link || link.origin !== location.origin || link.hasAttribute("download") || link.target
      || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey
      || link.pathname.startsWith("/api/") || link.pathname.startsWith("/apps/")) {
    return;
  }
  e.preventDefault();
  window.fily.navigate(link.pathname + link.search);
});
addEventListener("popstate", render);

// The heartbeat lets the host check the session with the identity provider in the background, not
// in a request the person waits for. If the session ended, request reloads the page, to go through sign-in.
// Only while the tab is visible: a forgotten tab must not keep the session alive past its idle time.
setInterval(async () => {
  if (document.hidden) {
    return;
  }
  await request("/api/session/heartbeat").catch(() => null);
}, 5 * 60 * 1000);

// The shell's own administration pages first, so they lead that section of the navigation.
if (user.isAdmin) {
  await import("/shell/admin-users.js");
  await import("/shell/admin-plugins.js");
}
// Loads the frontends of the plug-ins that are loaded now and hides those of unloaded ones. A browser
// cannot forget a module, so an app that comes back shows the entries it registered the first time.
async function refreshApps() {
  const apps = await request("/api/shell/apps").catch(() => null);
  if (!apps) {
    return;
  }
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
  renderTopBar();
  render();
}

await refreshApps();
connect();
// Plug-ins are loaded and unloaded while Fily runs: on the plug-ins page, and in other tabs or by others.
addEventListener("fily:apps-changed", refreshApps);
document.addEventListener("visibilitychange", () => {
  if (!document.hidden) {
    void refreshApps();
  }
});
