// The Roles view of the plug-ins page: every role, which plug-ins provide it and which need it.

import { icons, element, icon, collapsible, ruleTag, code, copyButton } from "./admin-plugins-parts.js";

const shownNeeders = 4;

function settingOf(role) {
  return `Fily__Roles__${role.key.replaceAll(".", "__")}`;
}

// Only an inactive provider shows an info icon, so the reason it is not loaded is found.
function pluginChip(page, plugin, className, note) {
  const chip = element("button", { className: `fy-role ${className}`, title: note ?? `Show details of ${plugin.name}`, textContent: plugin.name, onclick: () => page.openDetails(plugin.key) });
  if (note && !plugin.active) {
    chip.append(icon(icons.info, "width: 12px; height: 12px"));
  }
  return chip;
}

function providerNote(role, provider) {
  if (!provider.active) {
    return provider.note ?? "Not loaded.";
  }
  const active = role.providedBy.filter(p => p.active).length;
  if (role.cardinality === "ExactlyOne" && role.providedBy.length > 1) {
    return `Active: chosen by the deployment with ${settingOf(role)}.`;
  }
  return role.cardinality === "AtLeastOne" && active === 1 ? `The only ${role.name.toLowerCase()} plug-in, so it cannot be unloaded.` : null;
}

function providedBy(page, role) {
  const providers = [...role.providedBy].sort((a, b) => Number(b.active) - Number(a.active));
  const chips = providers.map(p => pluginChip(page, p, p.active ? "fy-role--provides" : "fy-role--inactive", providerNote(role, p)));
  if (role.missing) {
    chips.push(element("span", { className: "fy-role fy-role--missing", title: "No loaded plug-in provides this role, but something needs it." }, icon(icons.warning, "width: 12px; height: 12px"), "Missing"));
  } else if (chips.length === 0) {
    chips.push(element("span", { className: "fy-role fy-role--optional", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

// Roles that Fily itself uses, not a plug-in.
const filyNeeds = {
  "Fily.SignIn": "Fily needs at least one sign-in plug-in to start.",
  "Fily.Search": "The top search asks every search plug-in.",
};

function neededBy(page, role) {
  const chips = [];
  if (filyNeeds[role.key]) {
    chips.push(element("span", { className: "fy-role", title: filyNeeds[role.key], textContent: "Fily" }));
  }
  const needers = [...role.neededBy].sort((a, b) => (a.kind === "Required" ? 0 : 1) - (b.kind === "Required" ? 0 : 1));
  for (const needer of needers.slice(0, shownNeeders)) {
    const optional = needer.kind !== "Required";
    const chip = pluginChip(page, needer, optional ? "fy-role--optional" : "", null);
    if (optional) {
      chip.title = `${needer.name} uses it if it is there.`;
    }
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
    chips.push(element("span", { className: "fy-role fy-role--optional", textContent: "None" }));
  }
  return element("div", { className: "chips" }, ...chips);
}

function row(page, role) {
  const hint = [role.description, role.definedBy ? `Defined by ${role.definedBy.name}.` : null].filter(Boolean).join(" ");
  const name = element("div", { className: "fy-row", style: "gap: 4px 8px" }, element("span", { style: "font-weight: 600", textContent: role.name, title: hint }), element("span", { className: "fy-row", style: "gap: 4px; flex-wrap: nowrap" }, code(role.key), copyButton("Copy key", role.key)));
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
        element("th", { style: "width: 32%", textContent: "Provided by" }),
        element("th", { style: "width: 32%", textContent: "Needed by" }))),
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
