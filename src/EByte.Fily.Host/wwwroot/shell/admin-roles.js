// The Roles view of the plug-ins page: every role, which plug-ins provide it and which need it.

import { icons, element, icon, collapsible, ruleTag, code } from "./admin-plugins-parts.js";

const shownNeeders = 4;

function settingOf(role) {
  return `Fily__Roles__${role.key.replaceAll(".", "__")}`;
}

function pluginChip(page, plugin, className, title) {
  return element("button", { className: `fy-role ${className}`, title: title ?? `Show details of ${plugin.name}`, textContent: plugin.name, onclick: () => page.openDetails(plugin.key) });
}

function providedBy(page, role) {
  const chips = role.providedBy.map(p => {
    if (!p.active) {
      return pluginChip(page, p, "fy-role--inactive", p.note ?? "Not loaded.");
    }
    const chosen = role.cardinality === "ExactlyOne" && role.providedBy.length > 1 ? `Active: chosen by the deployment with ${settingOf(role)}.` : null;
    return pluginChip(page, p, "fy-role--provides", chosen);
  });
  if (role.missing) {
    chips.push(element("span", { className: "fy-role fy-role--missing", title: "No loaded plug-in provides this role, but something needs it." }, icon(icons.warning, "width: 12px; height: 12px"), "Missing"));
  } else if (chips.length === 0) {
    chips.push(element("span", { className: "fy-role fy-role--inactive", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

function neededBy(page, role) {
  const chips = [];
  if (role.key === "Fily.SignIn") {
    chips.push(element("span", { className: "fy-role", title: "Fily needs at least one sign-in plug-in to start.", textContent: "Fily" }));
  }
  const needers = [...role.neededBy].sort((a, b) => (a.kind === "Required" ? 0 : 1) - (b.kind === "Required" ? 0 : 1));
  for (const needer of needers.slice(0, shownNeeders)) {
    const optional = needer.kind !== "Required";
    const chip = pluginChip(page, needer, optional ? "fy-role--optional" : "", optional ? `${needer.name} uses it if it is there.` : null);
    if (optional) {
      chip.append(" · optional");
    }
    chips.push(chip);
  }
  if (needers.length > shownNeeders) {
    const rest = needers.slice(shownNeeders);
    chips.push(element("span", { className: "fy-role", title: rest.map(n => n.name).join(", "), textContent: `+${rest.length} more` }));
  }
  if (chips.length === 0) {
    chips.push(element("span", { style: "color: var(--ink-muted)", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

function row(page, role) {
  const name = element("div", { className: "fy-row", style: "gap: 6px" }, element("span", { style: "font-weight: 500", textContent: role.name }), code(role.key));
  if (role.description) {
    name.append(element("span", { title: role.description, tabIndex: 0, ariaLabel: role.description, style: "display: inline-flex; color: var(--ink-muted)" }, icon(icons.info, "width: 14px; height: 14px")));
  }
  return element("tr", {},
    element("td", {}, name,
      element("div", { className: "rules" }, ruleTag(role.cardinality)),
      role.definedBy ? element("div", { className: "fy-help", style: "margin: 2px 0 0; font-size: 12px", textContent: `Defined by ${role.definedBy.name}` }) : null),
    element("td", {}, providedBy(page, role)),
    element("td", {}, neededBy(page, role)));
}

function table(page, roles) {
  return element("div", { className: "fy-panel", style: "overflow-x: auto; padding: 0" },
    element("table", { className: "roles-table" },
      element("thead", {}, element("tr", {},
        element("th", { style: "width: 38%", textContent: "Role" }),
        element("th", { style: "width: 31%", textContent: "Provided by" }),
        element("th", { style: "width: 31%", textContent: "Needed by" }))),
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
