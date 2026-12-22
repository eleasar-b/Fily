// Building blocks the Users and groups page and its dialogs share: sizes, dates, avatars, quota bars.

import { element } from "./admin-plugins-parts.js";

export const userIcons = {
  user: "M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21a8 8 0 0 1 16 0",
  users: "M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM2 21a7 7 0 0 1 14 0M16 3.5a4 4 0 0 1 0 7M18 14a6 6 0 0 1 4 7",
  shield: "M12 3l8 3v6c0 4.5-3.4 8.3-8 9-4.6-.7-8-4.5-8-9V6z",
  arrow: "M9 6l6 6-6 6",
  check: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM8 12l3 3 5-6",
};

export const userStyles = new CSSStyleSheet();
userStyles.replaceSync(`
  .tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)); gap: 12px; }
  .tile { position: relative; padding: 16px; display: flex; flex-direction: column; gap: 4px; }
  .tile-label { font-size: 13px; line-height: 18px; color: var(--ink-muted); }
  .tile-value { font-size: 22px; line-height: 28px; font-weight: 600; }
  .tile-note { font-size: 12px; line-height: 16px; color: var(--ink-muted); }
  .tile > .fy-btn { position: absolute; top: 12px; right: 12px; }
  .tabs { display: flex; gap: 4px; border-bottom: 1px solid var(--border); }
  .tabs button { display: inline-flex; align-items: center; gap: 8px; padding: 8px 12px; background: none; border: 0; border-bottom: 2px solid transparent; margin-bottom: -1px; font: inherit; font-size: 14px; font-weight: 500; color: var(--ink-muted); cursor: pointer; }
  .tabs button[aria-selected="true"] { color: var(--ink); border-bottom-color: var(--primary); font-weight: 600; }
  .tabs .count { font-size: 11px; line-height: 16px; padding: 0 6px; border-radius: var(--radius-full); background: var(--surface-100); color: var(--ink-muted); font-weight: 500; }
  .fy-files td { color: var(--ink); height: 58px; }
  .fy-files tbody tr { cursor: pointer; }
  .who { display: flex; align-items: center; gap: 12px; min-width: 0; }
  .who-name { font-weight: 600; display: flex; align-items: center; gap: 8px; }
  .who-mail { color: var(--ink-muted); font-size: 13px; }
  .fy-badge--admin { background: var(--primary-subtle); color: var(--primary); border-color: var(--primary-subtle); }
  .qbar { width: 190px; max-width: 100%; height: 6px; border-radius: var(--radius-full); background: var(--surface-100); overflow: hidden; margin-bottom: 4px; }
  .qbar > i { display: block; height: 100%; border-radius: var(--radius-full); background: var(--primary); }
  .qbar--warning > i { background: var(--warning); }
  .qbar--danger > i { background: var(--danger); }
  .qbar--none { background: repeating-linear-gradient(90deg, var(--surface-100) 0 6px, transparent 6px 10px); }
  .qtext { font-size: 13px; }
  .qtext .muted, .muted { color: var(--ink-muted); }
  .avatars { display: inline-flex; align-items: center; }
  .avatars .fy-avatar { width: 26px; height: 26px; font-size: 10px; border: 2px solid var(--surface-0); margin-left: -6px; }
  .avatars .fy-avatar:first-child { margin-left: 0; }
  .split { display: flex; height: 8px; border-radius: var(--radius-full); background: var(--surface-100); overflow: hidden; }
  .split > i { display: block; height: 100%; }
  .legend { display: flex; flex-wrap: wrap; gap: 4px 16px; font-size: 13px; }
  .legend > span { display: inline-flex; align-items: center; gap: 6px; }
  .legend i { width: 8px; height: 8px; border-radius: 2px; display: inline-block; }
  .notice { display: flex; align-items: center; gap: 8px; font-size: 13px; color: var(--ink-muted); }
  .popover { position: absolute; z-index: 2; width: 290px; padding: 12px; display: flex; flex-direction: column; gap: 2px; background: var(--surface-0); border: 1px solid var(--border); border-radius: var(--radius-lg); box-shadow: var(--shadow-overlay); }
  .popover-title { font-weight: 600; margin-bottom: 4px; }
  .popover label.opt { display: flex; align-items: center; gap: 8px; min-height: 32px; }
  .popover label.opt input[type="radio"] { margin: 0; accent-color: var(--primary); }
  .popover [role="alert"]:empty { display: none; }
  .popover-actions { justify-content: flex-end; gap: 8px; margin-top: 4px; }
  .qinput { display: flex; width: 150px; height: 32px; border: 1px solid var(--border-strong); border-radius: var(--radius-md); background: var(--surface-0); }
  .qinput:focus-within { border-color: var(--primary); }
  .qinput--warning, .qinput--warning:focus-within { border-color: var(--warning); box-shadow: 0 0 0 3px color-mix(in srgb, var(--warning) 25%, transparent); }
  .qinput input { flex: 1; min-width: 0; border: 0; outline: 0; background: transparent; color: var(--ink); font: inherit; text-align: right; padding: 0 8px; appearance: textfield; }
  .qinput input:focus-visible, .qunit select:focus-visible { outline: none; }
  .qinput input::-webkit-inner-spin-button, .qinput input::-webkit-outer-spin-button { appearance: none; margin: 0; }
  .qunit { position: relative; display: flex; border-left: 1px solid var(--border); }
  .qunit select { appearance: none; border: 0; outline: 0; background: transparent; color: var(--ink); font: inherit; padding: 0 24px 0 8px; cursor: pointer; }
  .qunit select:focus-visible { box-shadow: inset 0 0 0 2px var(--focus); border-radius: 0 var(--radius-md) var(--radius-md) 0; }
  .qunit .fy-icon { position: absolute; right: 6px; top: 50%; width: 14px; height: 14px; transform: translateY(-50%); pointer-events: none; color: var(--ink); margin: 0; }
  .qinput > .fy-icon { width: 16px; height: 16px; color: var(--warning); align-self: center; margin-left: 8px; flex: none; }
  .members > div { display: grid; grid-template-columns: minmax(0, 1fr) 90px 130px; align-items: center; gap: 16px; padding: 8px 0; border-bottom: 1px solid var(--border); font-size: 14px; }
  .members > div:last-child { border-bottom: 0; }
  .members .qbar { width: 90px; margin: 0; }
  .members .qtext { text-align: right; color: var(--ink-muted); }
`);

const units = ["B", "KB", "MB", "GB", "TB", "PB"];

export function formatSize(bytes) {
  let value = bytes;
  let unit = 0;
  while (value >= 1024 && unit < units.length - 1) {
    value /= 1024;
    unit++;
  }
  return unit === 0 ? `${value} B` : `${value >= 100 || Number.isInteger(value) ? Math.round(value) : value.toFixed(1)} ${units[unit]}`;
}

const day = 24 * 60 * 60 * 1000;

export function formatDate(text) {
  return new Date(text).toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" });
}

// "Now", "2 hours ago", "Yesterday", "3 days ago", then the date.
export function formatLastActive(text) {
  const elapsed = Date.now() - new Date(text).getTime();
  if (elapsed < 10 * 60 * 1000) {
    return "Now";
  }
  if (elapsed < day) {
    const hours = Math.max(1, Math.floor(elapsed / (60 * 60 * 1000)));
    return elapsed < 60 * 60 * 1000 ? `${Math.floor(elapsed / 60000)} minutes ago` : `${hours} hour${hours === 1 ? "" : "s"} ago`;
  }
  const days = Math.floor(elapsed / day);
  return days === 1 ? "Yesterday" : days < 7 ? `${days} days ago` : formatDate(text);
}

export function initials(name) {
  const words = name.trim().split(/\s+/).filter(Boolean);
  return (words.length > 1 ? words[0][0] + words[words.length - 1][0] : name.slice(0, 2)).toUpperCase();
}

export function avatar(name, size = 32) {
  return element("span", { className: "fy-avatar", ariaHidden: "true", style: `width: ${size}px; height: ${size}px; flex: none`, textContent: initials(name) });
}

export function quotaLevel(user) {
  const used = user.storage.totalBytes;
  return user.quotaBytes === null ? "none" : used >= user.quotaBytes ? "danger" : user.isNearQuota ? "warning" : "ok";
}

// The bar and "18.2 GB of 50 GB (default)" or "8.7 GB · no limit".
export function quotaBar(user, label) {
  const level = quotaLevel(user);
  const bar = element("div", { className: `qbar ${level === "ok" ? "" : "qbar--" + level}` });
  if (level !== "none") {
    const percent = user.quotaBytes === 0 ? 100 : Math.min(100, user.storage.totalBytes / user.quotaBytes * 100);
    bar.append(element("i", { style: `width: ${percent}%` }));
    bar.setAttribute("role", "progressbar");
    bar.setAttribute("aria-label", label);
    bar.setAttribute("aria-valuenow", String(Math.round(percent)));
  }
  return bar;
}

export function quotaText(user, showDefault = true) {
  const used = formatSize(user.storage.totalBytes);
  return user.quotaBytes === null
    ? element("span", { className: "qtext" }, used, element("span", { className: "muted", textContent: " · no limit" }))
    : element("span", { className: "qtext" }, `${used} of ${formatSize(user.quotaBytes)}`, showDefault && user.quota === "Default" ? element("span", { className: "muted", textContent: " (default)" }) : null);
}

// Turns a failed response into its problem text.
export async function request(path, init) {
  const response = await fetch(path, init).catch(() => null);
  if (!response?.ok) {
    const problem = await response?.json().catch(() => null);
    throw new Error(problem?.detail ?? `Fily could not do this (${response?.status ?? "no connection"}).`);
  }
  return response.json();
}
