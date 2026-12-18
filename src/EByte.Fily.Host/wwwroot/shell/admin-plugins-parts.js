// Building blocks the plug-ins page, its details dialog and its roles view share.

export const icons = {
  plug: "M9 3v4M15 3v4M7 7h10v4a5 5 0 0 1-10 0zM12 16v5",
  settings: "M4 6h10M18 6h2M4 12h4M12 12h8M4 18h12M14 4v4M8 10v4M16 16v4",
  reload: "M20 12a8 8 0 1 1-2.3-5.7M20 4v5h-5",
  power: "M12 3v8M6.3 6.3a8 8 0 1 0 11.4 0",
  lock: "M7 11V8a5 5 0 0 1 10 0v3M5 11h14v10H5z",
  ban: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM5.6 5.6l12.8 12.8",
  info: "M12 21a9 9 0 1 0 0-18 9 9 0 0 0 0 18zM12 11v5M12 8h0",
  chevron: "M6 9l6 6 6-6",
  grid: "M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z",
  roles: "M7 7a3 3 0 1 0 0-.01M17 17a3 3 0 1 0 0-.01M17 4v6M14 7h6M4 17h6",
  filter: "M4 5h16l-6 7.5V19l-4 2v-8.5z",
  copy: "M9 9h11v11H9zM5 15H4V4h11v1",
  close: "M6 6l12 12M18 6L6 18",
  warning: "M12 4l9 16H3zM12 10v4M12 17h0",
};

export const pageStyles = new CSSStyleSheet();
pageStyles.replaceSync(`
  .fy-cards { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 16px; }
  summary { display: flex; align-items: center; gap: 6px; cursor: pointer; list-style: none; font-size: 13px; line-height: 18px; font-weight: 600; color: var(--ink-muted); }
  summary::-webkit-details-marker { display: none; }
  .fy-chev { transition: transform .15s; }
  details:not([open]) .fy-chev { transform: rotate(-90deg); }
  .card-title { margin: 0; font-size: 15px; line-height: 20px; font-weight: 600; flex: 1; min-width: 0; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .card-text { margin: 0; color: var(--ink); display: -webkit-box; -webkit-line-clamp: 3; -webkit-box-orient: vertical; overflow: hidden; }
  .card-foot { display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 10px 16px; border-top: 1px solid var(--border); background: var(--surface-50); min-height: 49px; }
  .card-foot .fy-btn--icon { width: 28px; }
  .card-foot .fy-icon { width: 16px; height: 16px; }
  /* The power button shows the state: running, stopped, or switched off by the deployment. */
  .power-on { color: var(--primary); border-color: var(--primary); }
  .power-off { color: var(--danger); border-color: var(--danger); }
  .power-locked { color: var(--warning); border-color: var(--warning); }
  .fy-code { line-height: 14px; display: inline-block; font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; font-size: 11.5px; color: var(--ink); background: var(--surface-100); border: 1px solid var(--border); border-radius: var(--radius-sm); padding: 1px 5px; overflow-wrap: anywhere; }
  .fy-role { display: inline-flex; align-items: center; gap: 4px; padding: 0 8px; border-radius: var(--radius-full); font: inherit; font-size: 12px; line-height: 18px; border: 1px solid var(--border); color: var(--ink); background: var(--surface-0); white-space: nowrap; text-decoration: none; cursor: pointer; }
  button.fy-role:hover { border-color: var(--border-strong); }
  span.fy-role { cursor: default; }
  .fy-role--provides { background: var(--primary-subtle); border-color: var(--primary-subtle); }
  .fy-role--inactive { background: transparent; border: 1px dashed var(--border-strong); color: var(--ink-muted); }
  button.fy-role--inactive:hover { border-color: var(--ink-muted); }
  .fy-role--missing { border-color: var(--danger); color: var(--danger); }
  .fy-role--optional { color: var(--ink-muted); border-style: dashed; }
  .rule { display: inline-flex; align-items: center; gap: 4px; padding: 0 6px 0 2px; border-radius: var(--radius-sm); background: var(--surface-100); color: var(--ink-muted); font-size: 11px; height: 18px; font-weight: 500; white-space: nowrap; }
  .rule-label { text-box: trim-both cap alphabetic; }
  .rules { display: flex; flex-wrap: wrap; gap: 4px; margin-top: 4px; }
  .roles-table { width: 100%; border-collapse: collapse; table-layout: fixed; min-width: 760px; }
  .roles-table th { text-align: left; font-size: 12px; line-height: 16px; font-weight: 500; color: var(--ink-muted); padding: 8px 12px; border-bottom: 1px solid var(--border); }
  .roles-table td { padding: 10px 12px; border-bottom: 1px solid var(--border); font-size: 13px; line-height: 20px; color: var(--ink); vertical-align: top; }
  .roles-table tr:last-child td { border-bottom: 0; }
  .chips { display: flex; flex-wrap: wrap; gap: 4px; }
  .list { border: 1px solid var(--border); border-radius: var(--radius-md); overflow: hidden; }
  .list > div { padding: 8px 12px; font-size: 13px; line-height: 20px; }
  .list > div + div { border-top: 1px solid var(--border); }
  .list > .list-head { display: flex; justify-content: space-between; padding: 4px 12px; background: var(--surface-50); font-size: 12px; line-height: 18px; font-weight: 600; color: var(--ink-muted); }
  .facts { margin: 0; display: grid; grid-template-columns: 120px minmax(0, 1fr); gap: 8px 16px; font-size: 13px; line-height: 20px; }
  .facts dt { color: var(--ink-muted); }
  .facts dd { margin: 0; min-width: 0; }
  .link { background: none; border: 0; padding: 0; font: inherit; font-weight: 500; color: var(--primary); cursor: pointer; text-align: left; }
  .link:hover { text-decoration: underline; }
  .filter { position: relative; display: block; width: 280px; max-width: 100%; }
  .filter > .fy-icon { position: absolute; left: 10px; top: 50%; transform: translateY(-50%); width: 16px; height: 16px; color: var(--ink-muted); pointer-events: none; }
  .filter > .fy-input { padding-left: 34px; padding-right: 72px; }
  .filter > span { display: flex; gap: 4px; position: absolute; right: 8px; top: 50%; transform: translateY(-50%); pointer-events: none; }
  /* A hidden bold copy keeps a segment as wide as when it is pressed, so the group does not jump. */
  .seg-label { display: inline-grid; }
  .seg-label::after { content: attr(data-text); font-weight: 600; visibility: hidden; height: 0; overflow: hidden; }
  kbd { font-family: var(--font-sans); font-size: 12px; line-height: 16px; color: var(--ink-muted); background: var(--surface-50); border: 1px solid var(--border); border-radius: var(--radius-sm); padding: 1px 6px; }
`);

export function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null && child !== undefined && child !== false));
  return node;
}

export function icon(path, style = "") {
  const span = element("span");
  span.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true" style="${style}"><path d="${path}"/></svg>`;
  return span.firstChild;
}

export function iconButton(label, path, onclick, extraClass = "") {
  return element("button", { className: `fy-btn fy-btn--secondary fy-btn--sm fy-btn--icon ${extraClass}`, title: label, ariaLabel: label, onclick }, icon(path));
}

// A disabled button gets no mouse events, so its tooltip sits on a wrapper that keyboard users reach too.
export function disabledButton(label, content, reason, extraClass = "", wide = false) {
  const button = element("button", { className: `fy-btn fy-btn--secondary ${wide ? "" : "fy-btn--sm fy-btn--icon"} ${extraClass}`, ariaLabel: `${label}: ${reason}`, disabled: true }, content);
  return element("span", { style: "display: inline-flex", tabIndex: 0, title: reason }, button);
}

export function segmentLabel(text) {
  const label = element("span", { className: "seg-label", textContent: text });
  label.dataset.text = text;
  return label;
}

export function chevron() {
  const svg = icon(icons.chevron, "width: 16px; height: 16px");
  svg.classList.add("fy-chev");
  return svg;
}

export function plural(count, word) {
  return `${count} ${word}${count === 1 ? "" : "s"}`;
}

// A section that opens and closes like the plug-in groups; remembers being closed across redraws.
export function collapsible(title, closed, content, { muted = true, count = null, gap = 12 } = {}) {
  const details = element("details", { className: "fy-stack", style: `gap: ${gap}px`, open: !closed.has(title) },
    element("summary", { style: muted ? "" : "color: var(--ink)" }, chevron(), element("span", { textContent: title }),
      count === null ? null : element("span", { style: "color: var(--ink-muted); font-weight: 500", textContent: String(count) })),
    content);
  details.addEventListener("toggle", () => {
    if (details.open) {
      closed.delete(title);
    } else {
      closed.add(title);
    }
  });
  return details;
}

function ruleIcon(text) {
  const wide = text.length > 1;
  const span = element("span");
  span.innerHTML = `<svg class="fy-icon" viewBox="0 0 ${wide ? 32 : 24} 24" aria-hidden="true" style="width: ${wide ? 19 : 14}px; height: 14px"><rect x="2" y="2" width="${wide ? 28 : 20}" height="20" rx="5" stroke-width="1.25"></rect><text x="${wide ? 16 : 12}" y="17" text-anchor="middle" font-size="15" font-weight="700" font-family="Inter, system-ui, sans-serif" fill="currentColor" stroke="none">${text}</text></svg>`;
  return span.firstChild;
}

const rules = {
  ExactlyOne: ["1", "Exactly one", "Exactly one plug-in must provide this role."],
  AtLeastOne: ["1+", "At least one", "At least one plug-in must provide this role."],
  Any: ["0+", "Any number", "Any number of plug-ins may provide this role."],
  Optional: ["1?", "Zero or one", "This plug-in uses one if it is there, and works without it."],
  Many: ["0+", "Any number", "This plug-in uses all of them, also none."],
};

// The rule tag of a role (its cardinality) or of an optional need.
export function ruleTag(rule) {
  const [symbol, label, title] = rules[rule];
  return element("span", { className: "rule", title }, ruleIcon(symbol), element("span", { className: "rule-label", textContent: label }));
}

// Fily itself, which is no plug-in: a greyed chip with a lock.
export function filyChip(title) {
  return element("span", { className: "fy-role", title: title ?? "", style: "color: var(--ink-muted); background: var(--surface-100)" }, icon(icons.lock, "width: 12px; height: 12px"), "Fily core");
}

export function copyButton(label, text) {
  const button = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon", style: "width: 24px; height: 24px; min-height: 24px; padding: 0", ariaLabel: label, title: "Copy" }, icon(icons.copy, "width: 14px; height: 14px"));
  button.onclick = () => window.fily.copy(text, button).catch(() => {});
  return button;
}

export function code(text) {
  return element("span", { className: "fy-code", textContent: text });
}

// What the card shows about the plug-in on all instances together.
export function stateOf(plugin) {
  const instances = plugin.instances;
  const behind = plugin.stage === "Feature" ? instances.filter(i => i.generation < plugin.generation) : [];
  if (behind.length > 0) {
    const done = instances.length - behind.length;
    return { busy: true, badge: "neutral", text: plugin.loaded ? "Loading" : "Unloading", detail: `Done on ${done} of ${plural(instances.length, "instance")}.` };
  }

  const failed = instances.filter(i => i.state === "Failed");
  if (failed.length > 0) {
    const where = failed.length < instances.length ? ` (on ${failed.map(i => i.instance).join(", ")})` : "";
    return { problem: true, badge: "danger", text: "Failed", detail: `${failed[0].error ?? "The plug-in could not be loaded."}${where}` };
  }

  const leaked = instances.filter(i => i.state === "Leaked");
  if (leaked.length > 0) {
    return {
      problem: true,
      badge: "warning",
      text: "Memory not freed",
      detail: `Unloaded, but ${leaked.length} of ${plural(instances.length, "instance")} (${leaked.map(i => i.instance).join(", ")}) still ${leaked.length === 1 ? "holds" : "hold"} it in memory. Restarting ${leaked.length === 1 ? "that instance" : "them"} frees it.`,
    };
  }

  const loaded = instances.filter(i => i.state === "Loaded").length;
  if (instances.length > 0 && loaded > 0 && loaded < instances.length) {
    return { problem: true, badge: "warning", text: `Loaded on ${loaded} of ${instances.length}`, detail: `Not loaded on ${instances.filter(i => i.state !== "Loaded").map(i => i.instance).join(", ")}.` };
  }

  const isLoaded = instances.length > 0 ? loaded > 0 : plugin.loaded;
  return isLoaded ? { loaded: true, badge: "success", text: "Loaded" }
    : plugin.lockedBy ? { disabled: true, badge: "warning", text: "Disabled" }
    : plugin.inactiveReason ? { disabled: true, badge: "warning", text: "Disabled", detail: plugin.inactiveReason }
    : { badge: "neutral", text: "Unloaded" };
}

export function stateBadge(state) {
  const badge = element("span", { className: `fy-badge fy-badge--${state.badge}` }, state.text);
  if (state.detail) {
    badge.title = state.detail;
    badge.tabIndex = 0;
    badge.ariaLabel = `${state.text}: ${state.detail}`;
    if (!state.busy) {
      badge.append(icon(icons.info, "width: 12px; height: 12px"));
    }
  }
  return badge;
}
