// My account: the signed-in person's profile from the identity provider, their storage split as the
// quota counts it, and this browser's session.

import { icon } from "./icon.js";
import { formatSize, initials, usageLevel } from "./format.js";

const icons = {
  shield: "M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z",
  external: "M14 4h6v6M20 4l-9 9M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5",
  lock: "M6 11h12v10H6zM8 11V7a4 4 0 0 1 8 0v4",
  signOut: "M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3M10 17l5-5-5-5M15 12H3",
};
const shownGroups = 5;
const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" });
const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: "short" });

const styles = new CSSStyleSheet();
styles.replaceSync(`
  .page { max-width: 760px; width: 100%; margin: 0 auto; display: flex; flex-direction: column; gap: 20px; }
  h1 { margin: 0; font-size: 22px; line-height: 28px; font-weight: 600; }
  .card { border: 1px solid var(--border); border-radius: var(--radius-lg); background: var(--surface-0); }
  .card > h2 { margin: 0; padding: 16px 20px; border-bottom: 1px solid var(--border); font-size: 16px; line-height: 24px; font-weight: 600; }
  .card-body { padding: 16px 20px; display: flex; flex-direction: column; gap: 16px; }
  .facts { margin: 0; display: grid; grid-template-columns: 160px minmax(0, 1fr); gap: 8px 16px; font-size: 13px; line-height: 20px; }
  .facts dt { color: var(--ink-muted); }
  .facts dd { margin: 0; min-width: 0; overflow-wrap: anywhere; }
  .chips { display: flex; flex-wrap: wrap; gap: 6px; }
  .chip { display: inline-flex; align-items: center; gap: 4px; padding: 0 8px; border-radius: var(--radius-full); font: inherit; font-size: 12px; line-height: 20px; border: 1px solid var(--border); color: var(--ink); background: var(--surface-0); white-space: nowrap; }
  button.chip { cursor: pointer; }
  button.chip:hover { border-color: var(--border-strong); }
  .chip--admin { background: var(--primary-subtle); border-color: var(--primary-subtle); font-weight: 600; }
  .chip .fy-icon { width: 12px; height: 12px; }
  .note { margin: 0; display: flex; gap: 6px; align-items: center; }
  .note .fy-icon { width: 14px; height: 14px; flex: none; }
  .bar { display: flex; height: 10px; border-radius: var(--radius-full); overflow: hidden; background: var(--surface-100); }
  .legend { display: flex; flex-wrap: wrap; gap: 8px 20px; }
  .legend i, .bar i { display: block; }
  .legend i { width: 10px; height: 10px; border-radius: 3px; }
  a.fy-btn { text-decoration: none; }
  a.fy-btn .fy-icon, .fy-btn .fy-icon { width: 16px; height: 16px; }
`);

function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null));
  return node;
}

function card(title, ...children) {
  return element("section", { className: "card" }, element("h2", { textContent: title }), element("div", { className: "card-body" }, ...children));
}

// The browser and system from the user agent, such as "Firefox on Windows"; null if neither is known.
function describeBrowser(userAgent) {
  const browser = [["Edg/", "Edge"], ["OPR/", "Opera"], ["Firefox/", "Firefox"], ["Chrome/", "Chrome"], ["Safari/", "Safari"]].find(([token]) => userAgent.includes(token))?.[1];
  const system = [["Windows", "Windows"], ["Android", "Android"], ["iPhone", "iOS"], ["iPad", "iPadOS"], ["Mac OS X", "macOS"], ["CrOS", "ChromeOS"], ["Linux", "Linux"]].find(([token]) => userAgent.includes(token))?.[1];
  return browser && system ? `${browser} on ${system}` : browser ?? system ?? null;
}

// "today at 08:12" or "on 12 Dec 2026 at 08:12".
function describeTime(time) {
  const date = new Date(time);
  const today = new Date().toDateString() === date.toDateString();
  return `${today ? "today" : `on ${dateFormat.format(date)}`} at ${timeFormat.format(date)}`;
}

function groupChips(groups) {
  if (groups.length === 0) {
    return element("span", { className: "fy-muted", textContent: "None" });
  }
  const chips = groups.map(g => element("span", { className: "chip", textContent: g }));
  const hidden = chips.length > shownGroups + 1 ? chips.splice(shownGroups) : [];
  if (hidden.length > 0) {
    const more = element("button", { type: "button", className: "chip", textContent: `+${hidden.length} more` });
    more.onclick = () => {
      more.replaceWith(...hidden);
    };
    chips.push(more);
  }
  return element("div", { className: "chips" }, ...chips);
}

function profile(user) {
  const manage = user.accountPageUrl
    ? element("a", { className: "fy-btn fy-btn--secondary", href: user.accountPageUrl, target: "_blank", rel: "noopener", title: "Opens the account page of your identity provider" }, "Manage account", icon(icons.external))
    : null;
  return card("Profile",
    element("div", { className: "fy-row", style: "gap: 16px; flex-wrap: nowrap" },
      element("span", { className: "fy-avatar", style: "width: 56px; height: 56px; font-size: 18px; flex: none", ariaHidden: "true", textContent: initials(user.name) }),
      element("div", { style: "flex: 1; min-width: 0" },
        element("div", { className: "fy-row", style: "gap: 8px" },
          element("span", { style: "font-size: 18px; line-height: 24px; font-weight: 600; overflow-wrap: anywhere", textContent: user.name }),
          user.isAdmin ? element("span", { className: "chip chip--admin" }, icon(icons.shield), "Admin") : null),
        user.email ? element("div", { className: "fy-help", textContent: user.email }) : null),
      manage),
    element("dl", { className: "facts" },
      element("dt", { textContent: "Name" }), element("dd", { textContent: user.name }),
      element("dt", { textContent: "Email" }), element("dd", { textContent: user.email ?? "Not set" }),
      element("dt", { textContent: "Member since" }), element("dd", { textContent: dateFormat.format(new Date(user.created)) }),
      element("dt", { textContent: "Groups" }), element("dd", {}, groupChips(user.groups))),
    element("p", { className: "fy-help note" }, icon(icons.lock), "Your name, email and groups come from your identity provider and update at each sign-in."));
}

function storage(user) {
  const { filesBytes, trashBytes, uploadBytes } = user.storage;
  const used = filesBytes + trashBytes + uploadBytes;
  const quota = user.quotaBytes;
  // Without a quota the bar shows only how the usage splits.
  const scale = quota ?? used;
  const parts = [
    { label: "Files", bytes: filesBytes, color: "var(--primary)" },
    { label: "Trash", bytes: trashBytes, color: "var(--warning)" },
    { label: "Unfinished uploads", bytes: uploadBytes, color: "var(--ink-muted)" },
  ];
  const bar = element("div", { className: "bar", role: "img", ariaLabel: parts.map(p => `${p.label} ${formatSize(p.bytes)}`).join(", ") },
    ...parts.map(p => {
      const segment = element("i");
      segment.style.cssText = `width: ${scale > 0 ? Math.min(100, p.bytes / scale * 100) : 0}%; background: ${p.color}`;
      return segment;
    }));
  const level = usageLevel(used, quota);
  const free = quota === null ? "No limit" : used >= quota ? "Storage full" : `${formatSize(quota - used)} free`;
  return card("Storage",
    element("div", { className: "fy-row", style: "justify-content: space-between; align-items: baseline" },
      element("span", {},
        element("span", { style: "font-size: 24px; line-height: 32px; font-weight: 600", textContent: formatSize(used) }), " ",
        element("span", { className: "fy-muted", textContent: quota === null ? "used" : `of ${formatSize(quota)} used` })),
      element("span", { className: "fy-help", style: level === "normal" ? "" : `color: var(--${level === "full" ? "danger" : "warning"})`, textContent: free })),
    bar,
    element("div", { className: "legend" }, ...parts.map(p => {
      const swatch = element("i");
      swatch.style.background = p.color;
      return element("span", { className: "fy-row", style: "gap: 6px" }, swatch, `${p.label} ${formatSize(p.bytes)}`);
    })),
    quota === null ? null : element("p", { className: "fy-help", style: "margin: 0", textContent: "Need more space? Ask an administrator." }));
}

function signOutOther(session, client, myAccount) {
  const button = element("button", { type: "button", className: "fy-btn fy-btn--secondary", ariaLabel: `Sign out ${client ?? "this session"}` }, icon(icons.signOut), "Sign out");
  button.onclick = () => endSession(session, button, myAccount);
  return element("span", { className: "fy-row", style: "gap: 8px; flex-direction: row-reverse" }, button);
}

// Ends another session; its browser is signed out at its next request.
async function endSession(session, button, myAccount) {
  button.disabled = true;
  const response = await fetch(`/api/me/sessions/${session.id}`, { method: "DELETE" }).catch(() => null);
  // Gone already (404) is what was wanted too.
  if (response?.ok || response?.status === 404) {
    myAccount._load();
    return;
  }
  button.disabled = false;
  button.nextElementSibling?.remove();
  button.after(element("span", { className: "fy-help", style: "color: var(--danger)", role: "alert", textContent: "Could not sign out this session. Try again." }));
}

// This browser first, with Sign out; then the person's other signed-in browsers and clients, each with Sign out too.
function sessions(user, myAccount) {
  const rows = user.sessions.map(session => {
    const client = session.client ? describeBrowser(session.client) : null;
    const details = session.isCurrent
      ? [`Signed in ${describeTime(session.created)}`, client]
      : [`Signed in ${describeTime(session.created)}`, `last active ${describeTime(session.lastActive)}`];
    return element("div", { className: "fy-row", style: "justify-content: space-between" },
      element("span", {},
        element("span", { style: "display: block; font-weight: 600", textContent: session.isCurrent ? "This browser" : client ?? "Unknown client" }),
        element("span", { className: "fy-help", textContent: details.filter(Boolean).join(" · ") })),
      // A form, so signing out is a POST that other sites cannot trigger with a link.
      session.isCurrent
        ? element("form", { method: "post", action: "/auth/sign-out", style: "margin: 0" },
          element("button", { className: "fy-btn fy-btn--secondary" }, icon(icons.signOut), "Sign out"))
        : signOutOther(session, client, myAccount));
  });
  return card("Sessions", ...(rows.length > 0 ? rows : [element("p", { className: "fy-help", style: "margin: 0", textContent: "No sessions recorded yet." })]));
}

class MyAccount extends HTMLElement {
  connectedCallback() {
    if (!this.shadowRoot) {
      this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles, styles];
    }
    this._load();
  }

  async _load() {
    const page = element("div", { className: "fy page" }, element("h1", { textContent: "My account" }));
    try {
      const response = await fetch("/api/me");
      if (!response.ok) {
        throw new Error(`${response.status} ${response.statusText}`);
      }
      const user = await response.json();
      page.append(profile(user), storage(user), sessions(user, this));
    } catch (error) {
      page.append(element("p", { className: "fy-help", style: "color: var(--danger)", role: "alert", textContent: `Fily could not load your account: ${error.message}` }));
    }
    this.shadowRoot.replaceChildren(page);
  }
}

customElements.define("fily-my-account", MyAccount);
