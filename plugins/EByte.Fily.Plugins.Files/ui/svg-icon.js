import { svg } from "lit";

/** An icon of the design system from SVG path data. */
export function icon(pathData, className = "fy-icon") {
  return svg`<svg class=${className} viewBox="0 0 24 24" aria-hidden="true"><path d=${pathData}></path></svg>`;
}
