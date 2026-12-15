// An icon of the design system: SVG path data (24x24, stroked) as an element. The path data comes from
// plug-ins, so it goes in as an attribute value, never as HTML.

export function icon(pathData) {
  const svg = document.createElementNS("http://www.w3.org/2000/svg", "svg");
  svg.setAttribute("class", "fy-icon");
  svg.setAttribute("viewBox", "0 0 24 24");
  svg.setAttribute("aria-hidden", "true");
  const path = document.createElementNS("http://www.w3.org/2000/svg", "path");
  path.setAttribute("d", pathData ?? "");
  svg.append(path);
  return svg;
}
