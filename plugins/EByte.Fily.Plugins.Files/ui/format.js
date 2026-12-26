const sizeFormat = new Intl.NumberFormat(undefined, { maximumFractionDigits: 1 });

/** A byte count for people: 1.5 MB. */
export function formatSize(bytes) {
  const units = ["B", "KB", "MB", "GB", "TB"];
  let unit = 0;
  while (bytes >= 1024 && unit < units.length - 1) {
    bytes /= 1024;
    unit++;
  }
  return `${sizeFormat.format(bytes)} ${units[unit]}`;
}

const timeFormat = new Intl.DateTimeFormat(undefined, { timeStyle: "short" });
const dayFormat = new Intl.DateTimeFormat(undefined, { dateStyle: "medium" });
const relativeDayFormat = new Intl.RelativeTimeFormat(undefined, { numeric: "auto" });

/** A date for a list: "Today, 14:02", "Yesterday", or "3 Dec 2026" further back. */
export function formatDate(value, now = new Date()) {
  const date = new Date(value);
  const days = Math.round((startOfDay(now) - startOfDay(date)) / 86_400_000);
  if (days === 0) {
    return `${capitalize(relativeDayFormat.format(0, "day"))}, ${timeFormat.format(date)}`;
  }
  return days === 1 ? capitalize(relativeDayFormat.format(-1, "day")) : dayFormat.format(date);
}

/** A remaining time for people: "about 30 s left", "about 4 min left". */
export function formatTimeLeft(seconds) {
  if (seconds < 60) {
    return `about ${Math.max(1, Math.round(seconds))} s left`;
  }
  return seconds < 3600 ? `about ${Math.round(seconds / 60)} min left` : `about ${sizeFormat.format(seconds / 3600)} h left`;
}

function startOfDay(date) {
  return new Date(date.getFullYear(), date.getMonth(), date.getDate());
}

function capitalize(text) {
  return text.charAt(0).toLocaleUpperCase() + text.slice(1);
}

/** Whether a folder name in a path is too short to be worth cutting off; the path then shows it in full (data-short). */
export function isShortName(name) {
  return name.length <= 8;
}
