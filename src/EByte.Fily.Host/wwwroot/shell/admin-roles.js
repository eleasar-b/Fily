// The Roles view of the plug-ins page: every role, which plug-ins provide it and which need it.

import { icons, element, icon, collapsible, ruleTag, code, copyButton, filyChip } from "./admin-plugins-parts.js";

const shownNeeders = 4;

function settingOf(role) {
  return `Fily__Roles__${role.key.replaceAll(".", "__")}`;
}

// Only a provider that the role selection turned off shows an info icon, with the setting that did it.
function pluginChip(page, plugin, className, note) {
  const chip = element("button", { className: `fy-role ${className}`, textContent: plugin.name, onclick: () => page.openDetails(plugin.key) });
  if (note) {
    chip.title = note;
    chip.append(icon(icons.info, "width: 12px; height: 12px"));
  }
  return chip;
}

function providedBy(page, role) {
  const providers = [...role.providedBy].sort((a, b) => Number(b.active) - Number(a.active));
  const chips = providers.map(p => (p.key === "Fily" ? filyChip() : pluginChip(page, p, p.active ? "fy-role--provides" : "fy-role--inactive", !p.active && p.note ? `Implicitly disabled by ${settingOf(role)}` : null)));
  if (role.missing) {
    chips.push(element("span", { className: "fy-role fy-role--missing" }, icon(icons.warning, "width: 12px; height: 12px"), "Missing"));
  } else if (chips.length === 0) {
    chips.push(element("span", { className: "fy-role fy-role--optional", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

// Roles that Fily itself uses, not a plug-in.
const filyNeeds = new Set(["Fily.SignIn", "Fily.Search"]);

function neededBy(page, role) {
  const chips = [];
  if (filyNeeds.has(role.key)) {
    chips.push(filyChip());
  }
  const needers = [...role.neededBy].sort((a, b) => (a.kind === "Required" ? 0 : 1) - (b.kind === "Required" ? 0 : 1));
  for (const needer of needers.slice(0, shownNeeders)) {
    const optional = needer.kind !== "Required";
    const chip = pluginChip(page, needer, optional ? "fy-role--optional" : "", null);
    if (optional) {
      chip.append(" · optional");
    }
    chips.push(chip);
  }
  if (needers.length > shownNeeders) {
    chips.push(element("span", { className: "fy-role", textContent: `+${needers.length - shownNeeders} more` }));
  }
  if (chips.length === 0) {
    chips.push(element("span", { className: "fy-role fy-role--optional", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

function row(page, role) {
  const name = element("div", { className: "fy-row", style: "gap: 4px 8px" }, element("span", { style: "font-weight: 600", textContent: role.name }), element("span", { className: "fy-row", style: "gap: 4px; flex-wrap: nowrap" }, code(role.key), copyButton("Copy key", role.key)));
  return element("tr", {},
    element("td", {}, name, element("div", { className: "rules", style: "margin-top: 6px" }, ruleTag(role.cardinality))),
    element("td", {}, providedBy(page, role)),
    element("td", {}, neededBy(page, role)));
}

function table(page, roles) {
  return element("div", { className: "fy-panel", style: "overflow-x: auto; padding: 0" },
    element("table", { className: "roles-table" },
      element("thead", {}, element("tr", {},
        element("th", { style: "width: 36%", textContent: "Role" }),
        element("th", { style: "width: 32%", textContent: "Currently provided by" }),
        element("th", { style: "width: 32%", textContent: "Currently needed by" }))),
      element("tbody", {}, ...roles.map(r => row(page, r)))));
}

export function isProblem(role) {
  return role.missing;
}

export function rolesView(page, roles, show, query) {
  const text = query.trim().toLowerCase();
  const shown = roles
    .filter(r => show === "all" || isProblem(r))
    .filter(r => text === "" || [r.name, r.key, ...r.providedBy.map(p => p.name), ...r.neededBy.map(n => n.name)].some(t => t.toLowerCase().includes(text)));
  const fily = shown.filter(r => !r.definedBy);
  const others = shown.filter(r => r.definedBy);
  return [
    shown.length === 0 ? element("p", { className: "fy-help", textContent: "No role matches." }) : null,
    fily.length > 0 ? collapsible("Fily roles", page._closed, table(page, fily)) : null,
    others.length > 0 ? collapsible("Roles from other plug-ins", page._closed, table(page, others)) : null,
  ];
}
