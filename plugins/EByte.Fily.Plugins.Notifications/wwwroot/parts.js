// Building blocks of the bell's panel: elements, icons, one notification as a row, and its time.

const icons = {
  bell: "M18 8a6 6 0 1 0-12 0c0 7-3 9-3 9h18s-3-2-3-9M13.7 21a2 2 0 0 1-3.4 0",
  people: "M16 19v-1a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v1M9.5 10a3 3 0 1 0 0-6 3 3 0 0 0 0 6zM21 19v-1a4 4 0 0 0-3-3.9M16 4.1a3 3 0 0 1 0 5.8",
  storage: "M4 6c0-1.7 3.6-3 8-3s8 1.3 8 3-3.6 3-8 3-8-1.3-8-3zM4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3",
  close: "M6 6l12 12M18 6 6 18",
  info: "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM12 11v5M12 8h.01",
};
const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: "short" });
const dayFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" });
const fullFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "full", timeStyle: "short" });
const relativeFormat = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" });

export function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children.filter(child => child !== null));
  return node;
}

export function icon(name) {
  const template = document.createElement("template");
  template.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="${icons[name]}"/></svg>`;
  return template.content.firstChild;
}

/** When something happened: "5 minutes ago", "2 hours ago", "Yesterday, 16:20", or "23 Dec 2026" further back. */
function formatTime(date, now = new Date()) {
  const minutes = Math.max(0, Math.floor((now - date) / 60_000));
  const days = Math.round((startOfDay(now) - startOfDay(date)) / 86_400_000);
  if (minutes < 60) {
    return capitalize(relativeFormat.format(-minutes, "minute"));
  }
  if (days <= 0) {
    return capitalize(relativeFormat.format(-Math.floor(minutes / 60), "hour"));
  }
  return days === 1 ? `${capitalize(relativeFormat.format(-1, "day"))}, ${timeFormat.format(date)}` : dayFormat.format(date);
}

function startOfDay(date) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

function capitalize(text) {
  return text.charAt(0).toLocaleUpperCase() + text.slice(1);
}

// The sentence, with the person who did it in bold if it starts with them.
function sentence({ detail, params }) {
  const actor = params.actor;
  return typeof actor === "string" && actor && detail.startsWith(actor)
    ? element("span", {}, element("b", { textContent: actor }), detail.slice(actor.length))
    : element("span", { textContent: detail });
}

/** One notification as a list item: a link (or a button without one) and, beside it, the button that deletes it. */
export function row(notification, onOpen, onDelete) {
  const created = new Date(notification.created);
  const text = sentence(notification);
  text.append(element("time", { dateTime: notification.created, title: fullFormat.format(created), textContent: formatTime(created) }));
  const open = notification.link
    ? element("a", { className: "open", href: notification.link })
    : element("button", { className: "open", type: "button" });
  const isStorage = notification.code.startsWith("fily.storage-");
  open.append(
    element("span", { className: isStorage ? "icon icon--warning" : "icon" }, icon(isStorage ? "storage" : notification.params.actor ? "people" : "bell")),
    text);
  open.addEventListener("click", onOpen);
  // The middle button opens a link too, but is no click.
  open.addEventListener("auxclick", e => {
    if (notification.link && e.button === 1) {
      onOpen(e);
    }
  });
  const remove = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon delete", type: "button", ariaLabel: "Delete notification", title: "Delete" }, icon("close"));
  remove.addEventListener("click", onDelete);
  const item = element("li", {}, open, notification.isRead ? null : element("i", { role: "img", ariaLabel: "Unread" }), remove);
  item.dataset.id = notification.id;
  return item;
}
