// Formatting the shell's pages share.

const units = ["B", "KB", "MB", "GB", "TB", "PB"];
const numberFormat = new Intl.NumberFormat("en", { maximumFractionDigits: 1 });

// A size in bytes as number and unit, such as ["18.2", "GB"]; 1 KB is 1024 bytes, as everywhere in Fily.
export function sizeParts(bytes) {
  let unit = 0;
  while (bytes >= 1024 && unit < units.length - 1) {
    bytes /= 1024;
    unit++;
  }
  return [numberFormat.format(bytes), units[unit]];
}

/** A size in bytes, such as "18.2 GB". */
export function formatSize(bytes) {
  return sizeParts(bytes).join(" ");
}

/** Used of quota, with the unit once if both share it: "18.2 of 50 GB", else "800 MB of 50 GB". */
export function formatUsage(usedBytes, quotaBytes) {
  const [used, usedUnit] = sizeParts(usedBytes);
  const [quota, quotaUnit] = sizeParts(quotaBytes);
  return usedUnit === quotaUnit ? `${used} of ${quota} ${quotaUnit}` : `${used} ${usedUnit} of ${quota} ${quotaUnit}`;
}

/** The initials of a name, at most two: "Ada Lovelace" is "AL". */
export function initials(name) {
  return name.split(/\s+/).filter(Boolean).map(part => part[0]).join("").slice(0, 2).toUpperCase();
}

/** How full a quota is, for colours: "full" from 100 %, "warning" from 90 %, else "normal". */
export function usageLevel(usedBytes, quotaBytes) {
  if (quotaBytes === null) {
    return "normal";
  }
  return usedBytes >= quotaBytes ? "full" : usedBytes >= quotaBytes * 0.9 ? "warning" : "normal";
}
