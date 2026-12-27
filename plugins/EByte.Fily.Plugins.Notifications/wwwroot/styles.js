// The bell and its panel, on top of the shell's design system.
export const styles = new CSSStyleSheet();
styles.replaceSync(`
  .bell { position: relative; }
  .bell[data-unread]::after { content: ""; position: absolute; top: 6px; right: 6px; width: 8px; height: 8px; border-radius: 50%; background: var(--primary); box-shadow: 0 0 0 2px var(--surface-0); }
  .bell[aria-expanded="true"] { background: var(--surface-100); }
  .panel { position: fixed; top: calc(var(--topbar-height) + 4px); right: var(--space-6); z-index: 20; width: 400px; max-width: calc(100vw - 2 * var(--space-6)); max-height: calc(100vh - var(--topbar-height) - 4px - var(--space-6)); display: flex; flex-direction: column; overflow: hidden; background: var(--surface-0); border: 1px solid var(--border); border-radius: var(--radius-lg); box-shadow: var(--shadow-overlay); }
  .panel[hidden] { display: none; }
  .head { display: flex; align-items: center; gap: var(--space-1); padding: var(--space-3) var(--space-2) var(--space-3) var(--space-4); border-bottom: 1px solid var(--border); }
  h2 { flex: 1; margin: 0; font-size: 16px; line-height: 24px; font-weight: 600; }
  .problem { margin: 0; padding: var(--space-3) var(--space-4); border-bottom: 1px solid var(--border); color: var(--danger); }
  .problem:empty { display: none; }
  .scroll { overflow-y: auto; }
  ul { margin: 0; padding: 0; list-style: none; }
  li { position: relative; border-bottom: 1px solid var(--border); }
  .open { box-sizing: border-box; display: grid; grid-template-columns: 32px 1fr; gap: var(--space-3); align-items: center; width: 100%; padding: var(--space-3) var(--space-12) var(--space-3) var(--space-4); border: 0; background: none; color: var(--ink); font: inherit; font-size: 14px; line-height: 20px; text-align: left; text-decoration: none; overflow-wrap: anywhere; cursor: pointer; }
  li:hover .open { background: var(--surface-50); color: var(--ink); }
  .open:focus-visible { outline: 2px solid var(--focus); outline-offset: -2px; }
  b { font-weight: 600; }
  time { display: block; margin-top: 2px; font-size: 12px; line-height: 16px; color: var(--ink-muted); }
  .icon { width: 32px; height: 32px; border-radius: 50%; display: grid; place-items: center; background: var(--surface-100); color: var(--ink-muted); }
  .icon--warning { color: var(--warning); }
  .icon .fy-icon { width: 16px; height: 16px; }
  i { position: absolute; right: 22px; top: 50%; width: 8px; height: 8px; margin-top: -4px; border-radius: 50%; background: var(--primary); }
  /* The X takes the place of the unread dot */
  .delete { position: absolute; right: var(--space-2); top: 50%; transform: translateY(-50%); opacity: 0; }
  li:hover .delete, li:has(:focus-visible) .delete { opacity: 1; }
  li:hover i, li:has(:focus-visible) i { visibility: hidden; }
  /* Without a pointer that hovers, both show side by side */
  @media (hover: none) {
    .delete { opacity: 1; }
    li i, li:hover i, li:has(:focus-visible) i { visibility: visible; right: 52px; }
    .open { padding-right: 72px; }
  }
  .foot { display: flex; justify-content: center; padding: var(--space-2); }
  .foot:empty { display: none; }
  .note { display: inline-flex; align-items: center; gap: 6px; padding: var(--space-2); font-size: 12px; line-height: 16px; color: var(--ink-muted); }
  .note .fy-icon { width: 16px; height: 16px; }
  .empty { padding: var(--space-8) var(--space-6); text-align: center; color: var(--ink-muted); font-size: 14px; line-height: 20px; }
`);
