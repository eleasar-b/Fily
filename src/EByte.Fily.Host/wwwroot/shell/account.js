// The signed-in person at the bottom of the sidebar: initials in a ring of used storage, the name and
// the usage. It opens the account menu upwards: name, email, My account and Sign out.

import { element } from "./dom.js";
import { icon } from "./icon.js";
import { request } from "./request.js";
import { formatSize, formatUsage, initials, usageLevel } from "./format.js";

const icons = {
  updown: "M8 9l4-4 4 4M8 15l4 4 4-4",
  person: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21v-1a6 6 0 0 1 6-6h4a6 6 0 0 1 6 6v1",
  signOut: "M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3M10 17l5-5-5-5M15 12H3",
};
const svgNamespace = "http://www.w3.org/2000/svg";
const circumference = 2 * Math.PI * 15;
const container = document.getElementById("account");
const refreshInterval = 60_000;
let refreshedAt = 0;
let refreshes = 0;
let storageChangedTimer;

function svgElement(name, attributes) {
  const node = document.createElementNS(svgNamespace, name);
  for (const [key, value] of Object.entries(attributes)) {
    node.setAttribute(key, value);
  }
  return node;
}

// Initials inside a ring that fills with the share of the quota in use; without a quota it stays empty.
function ring(user) {
  const used = user.storage.totalBytes;
  const share = user.quotaBytes ? Math.min(1, used / user.quotaBytes) : 0;
  const svg = svgElement("svg", { class: "fy-account__ring", width: 32, height: 32, viewBox: "0 0 36 36", "aria-hidden": "true" });
  svg.dataset.level = usageLevel(used, user.quotaBytes);
  svg.append(
    svgElement("circle", { cx: 18, cy: 18, r: 15, fill: "none", stroke: "var(--surface-100)", "stroke-width": 4 }),
    svgElement("circle", {
      cx: 18, cy: 18, r: 15, fill: "none", stroke: "currentColor", "stroke-width": 4, "stroke-linecap": "round",
      "stroke-dasharray": `${share * circumference} ${circumference}`, transform: "rotate(-90 18 18)", visibility: share > 0 ? "visible" : "hidden",
    }),
    Object.assign(svgElement("text", { x: 18, y: 22, "text-anchor": "middle", "font-size": 10, "font-weight": 600, fill: "var(--ink)" }), { textContent: initials(user.name) }));
  return svg;
}

const button = element("button", { type: "button", className: "fy-account__button", ariaHasPopup: "menu", ariaExpanded: "false" });
button.setAttribute("aria-controls", "account-menu");
const menu = element("div", { id: "account-menu", className: "fy-menu", role: "menu", hidden: true });
menu.style.cssText = "left: 0; right: 0; bottom: calc(100% + 4px)";
container.append(menu, button);

function items() {
  return [...menu.querySelectorAll('[role="menuitem"]')];
}

function open() {
  menu.hidden = false;
  button.ariaExpanded = "true";
  items()[0].focus();
}

function close(focusButton) {
  if (menu.hidden) {
    return;
  }
  menu.hidden = true;
  button.ariaExpanded = "false";
  if (focusButton) {
    button.focus();
  }
}

button.addEventListener("click", () => {
  if (menu.hidden) {
    open();
  } else {
    close(false);
  }
});
button.addEventListener("keydown", e => {
  if (e.key === "ArrowUp" || e.key === "ArrowDown") {
    e.preventDefault();
    open();
  }
});
menu.addEventListener("keydown", e => {
  const menuItems = items();
  const index = menuItems.indexOf(document.activeElement);
  if (e.key === "Escape") {
    close(true);
  } else if (e.key === "ArrowDown" || e.key === "ArrowUp") {
    e.preventDefault();
    menuItems[(index + (e.key === "ArrowDown" ? 1 : menuItems.length - 1)) % menuItems.length].focus();
  } else if (e.key === "Tab") {
    close(false);
  }
});
menu.addEventListener("click", e => {
  if (e.target.closest("a")) {
    close(false);
  }
});
document.addEventListener("click", e => {
  if (!container.contains(e.target)) {
    close(false);
  }
});

/** Shows the person, as /api/me returns them, in the sidebar. */
export function showAccount(user) {
  refreshedAt = performance.now();
  const used = user.storage.totalBytes;
  const usage = user.quotaBytes === null ? `${formatSize(used)} used` : formatUsage(used, user.quotaBytes);
  button.ariaLabel = `Account: ${user.name}, ${usage}`;
  button.replaceChildren(
    ring(user),
    element("span", { style: "min-width: 0" },
      element("span", { className: "fy-account__name", textContent: user.name, style: "display: block" }),
      element("span", { className: "fy-account__sub", textContent: usage })),
    icon(icons.updown));
  button.lastChild.style.cssText = "width: 16px; height: 16px; color: var(--ink-muted)";

  const myAccount = element("a", { href: "/account", role: "menuitem" }, icon(icons.person), "My account");
  // A form, so signing out is a POST that other sites cannot trigger with a link.
  const signOut = element("form", { method: "post", action: "/auth/sign-out" },
    element("button", { role: "menuitem" }, icon(icons.signOut), "Sign out"));
  menu.replaceChildren(
    element("div", { className: "fy-menu__head" },
      element("div", { className: "fy-account__name", textContent: user.name }),
      user.email ? element("div", { className: "fy-account__sub", style: "font-size: 13px; line-height: 20px", textContent: user.email }) : null),
    element("hr"),
    myAccount,
    signOut);
}

/**
 * Loads the person again, so the storage in the sidebar stays current; at most once a minute unless
 * forced, as summing up the storage of a big account costs the database. A failure keeps what is shown.
 */
export async function refreshAccount(force = false) {
  if (!force && performance.now() - refreshedAt < refreshInterval) {
    return;
  }
  refreshedAt = performance.now();
  const refresh = ++refreshes;
  const user = await request("/api/me").catch(() => null);
  // An older answer that comes last must not replace a newer one.
  if (user && refresh === refreshes) {
    showAccount(user);
  }
}

// The person's storage changed, in this tab or anywhere else: refresh once the changes settle, so a
// batch of uploads costs one request.
function refreshSoon() {
  clearTimeout(storageChangedTimer);
  storageChangedTimer = setTimeout(() => {
    void refreshAccount(true);
  }, 500);
}

addEventListener("fily:storage-changed", refreshSoon);
// Not forced, as every page load and every return to the tab connects; and spread out, as all tabs connect
// at once when the database comes back.
addEventListener("fily:connected", () => setTimeout(refreshAccount, Math.random() * 10_000));
