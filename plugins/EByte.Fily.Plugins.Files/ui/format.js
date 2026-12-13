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
