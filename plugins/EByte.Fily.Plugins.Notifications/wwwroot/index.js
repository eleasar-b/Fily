// The bell in the top bar: a dot while there are unread notifications, and a panel with the newest ones.
// It loads again whenever the server says that the person's notifications changed, in this tab or anywhere else.

import { element, icon, row } from "./parts.js";
import { styles } from "./styles.js";

const pageSize = 20;
const maxPageSize = 100;

async function request(path, init) {
  const response = await fetch(`/api/notifications${path}`, init);
  if (response.status === 401) {
    // The session ended; reloading sends the browser through sign-in and back here.
    location.reload();
  }
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? `${response.status} ${response.statusText}`);
  }
  return response.status === 204 ? null : response.json();
}

class NotificationBell extends HTMLElement {
  constructor() {
    super();
    this._items = [];
    this._nextCursor = null;
    this._unread = 0;
    this._loads = 0;
    this._refresh = this._refresh.bind(this);
    this._clickedOutside = this._clickedOutside.bind(this);
    this._keyPressed = this._keyPressed.bind(this);

    this._bell = element("button", { className: "fy-btn fy-btn--ghost fy-btn--icon bell", type: "button", ariaExpanded: "false" }, icon("bell"));
    this._bell.setAttribute("aria-controls", "panel");
    this._bell.addEventListener("click", () => this._toggle(this._panel.hidden));
    this._markAll = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm", type: "button", textContent: "Mark all as read" });
    this._markAll.addEventListener("click", () => this._change("/read", { method: "POST", headers: { "Content-Type": "application/json" }, body: "{}" }));
    this._clearAll = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm", type: "button", textContent: "Clear all" });
    this._clearAll.addEventListener("click", () => this._change("", { method: "DELETE" }));
    this._problem = element("p", { className: "fy-help problem", role: "alert" });
    this._list = element("ul");
    this._showOlder = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm", type: "button", textContent: "Show older" });
    this._showOlder.addEventListener("click", () => this._loadOlder());
    this._foot = element("div", { className: "foot" });
    this._scroll = element("div", { className: "scroll" }, this._list, this._foot);
    this._panel = element("section", { id: "panel", className: "panel", ariaLabel: "Notifications", hidden: true },
      element("div", { className: "head" }, element("h2", { textContent: "Notifications" }), this._markAll, this._clearAll),
      this._problem,
      this._scroll);

    const root = this.attachShadow({ mode: "open" });
    root.adoptedStyleSheets = [window.fily.styles, styles];
    root.append(element("div", { className: "fy" }, this._bell, this._panel));
    // Tabbing out of the panel closes it.
    this.addEventListener("focusout", e => {
      if (e.relatedTarget && e.relatedTarget !== this) {
        this._toggle(false);
      }
    });
  }

  connectedCallback() {
    addEventListener("fily:notifications-changed", this._refresh);
    addEventListener("fily:connected", this._refresh);
    document.addEventListener("click", this._clickedOutside);
    document.addEventListener("keydown", this._keyPressed);
    this._refresh();
  }

  disconnectedCallback() {
    removeEventListener("fily:notifications-changed", this._refresh);
    removeEventListener("fily:connected", this._refresh);
    document.removeEventListener("click", this._clickedOutside);
    document.removeEventListener("keydown", this._keyPressed);
    this._toggle(false);
  }

  _clickedOutside(e) {
    if (!e.composedPath().includes(this)) {
      this._toggle(false);
    }
  }

  _keyPressed(e) {
    if (e.key === "Escape" && !this._panel.hidden) {
      this._toggle(false);
      this._bell.focus();
    }
  }

  _toggle(open) {
    if (open === !this._panel.hidden) {
      return;
    }
    this._panel.hidden = !open;
    this._bell.ariaExpanded = String(open);
    // The next time it opens with the newest ones only.
    [this._items, this._nextCursor] = [[], null];
    this._list.replaceChildren();
    this._foot.replaceChildren();
    if (open) {
      this._refresh();
    }
  }

  /** Loads the number of unread ones and, while the panel is open, as many notifications as it shows. */
  async _refresh() {
    const load = ++this._loads;
    try {
      // shortcut: with more than 100 shown, the rest needs "Show older" again; load all pages if people keep that many.
      const limit = Math.min(maxPageSize, Math.max(pageSize, this._items.length));
      const [{ count }, page] = await Promise.all([request("/unread-count"), this._panel.hidden ? null : request(`?limit=${limit}`)]);
      // A later load won the race.
      if (load !== this._loads) {
        return;
      }
      this._unread = count;
      if (page && !this._panel.hidden) {
        [this._items, this._nextCursor] = [page.items, page.nextCursor];
      }
      this._problem.textContent = "";
      this._render(page !== null);
    } catch (error) {
      if (load === this._loads) {
        this._problem.textContent = error.message;
      }
    }
  }

  async _loadOlder() {
    const load = ++this._loads;
    this._showOlder.disabled = true;
    try {
      const page = await request(`?limit=${pageSize}&cursor=${encodeURIComponent(this._nextCursor)}`);
      if (load === this._loads) {
        const firstOlder = page.items[0]?.id;
        const wasFocused = this.shadowRoot.activeElement === this._showOlder || this.shadowRoot.activeElement === null;
        this._items = [...this._items, ...page.items];
        this._nextCursor = page.nextCursor;
        this._problem.textContent = "";
        this._render(true);
        // The keyboard goes on where the button was; the list does not jump.
        if (wasFocused) {
          [...this._list.children].find(i => i.dataset.id === firstOlder)?.querySelector(".open").focus({ preventScroll: true });
        }
      }
    } catch (error) {
      this._problem.textContent = error.message;
    } finally {
      this._showOlder.disabled = false;
    }
  }

  /** Changes notifications on the server, then shows what is there now; a failure shows in the panel. */
  async _change(path, init) {
    try {
      await request(path, init);
    } catch (error) {
      this._problem.textContent = error.message;
      return;
    }
    await this._refresh();
  }

  _open(e, notification) {
    if (!notification.isRead) {
      this._change("/read", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ ids: [notification.id] }) });
    }
    // With a modifier key the link opens in another tab, and the panel stays.
    if (notification.link && !(e.ctrlKey || e.metaKey || e.shiftKey || e.altKey)) {
      this._toggle(false);
    }
  }

  _render(withList) {
    const focused = this.shadowRoot.activeElement;
    this._bell.toggleAttribute("data-unread", this._unread > 0);
    this._bell.title = "Notifications";
    this._bell.ariaLabel = this._unread > 0 ? `Notifications, ${this._unread} unread` : "Notifications";
    this._markAll.disabled = this._unread === 0;
    if (!withList || this._panel.hidden) {
      return;
    }

    this._clearAll.disabled = this._items.length === 0;
    // Building the rows again drops the focus and the scroll position, and disabling a button its focus.
    const focusedIndex = [...this._list.children].indexOf(focused?.closest("li"));
    const focusedId = focused?.closest("li")?.dataset.id;
    const scrollTop = this._scroll.scrollTop;
    this._list.replaceChildren(...this._items.map(n => row(
      n,
      e => this._open(e, n),
      () => this._change(`/${encodeURIComponent(n.id)}`, { method: "DELETE" }))));
    this._foot.replaceChildren(this._items.length === 0
      ? element("div", { className: "empty", textContent: "No notifications. When someone shares something with you, it shows up here." })
      : this._nextCursor
        ? this._showOlder
        : element("span", { className: "note" }, icon("info"), "Notifications are deleted after 90 days."));
    this._scroll.scrollTop = scrollTop;
    if (focusedIndex >= 0) {
      const rows = [...this._list.children];
      const next = rows.find(i => i.dataset.id === focusedId) ?? rows[focusedIndex] ?? rows.at(-1);
      (next?.querySelector(focused.matches(".delete") ? ".delete" : ".open") ?? this._bell).focus({ preventScroll: true });
    } else if (focused?.disabled) {
      this._bell.focus();
    }
  }
}

customElements.define("fily-notification-bell", NotificationBell);
window.fily.registerTopBarItem({ element: "fily-notification-bell" });
