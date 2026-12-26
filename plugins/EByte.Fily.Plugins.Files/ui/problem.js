/** The sentence to show for a failed request's Problem Details; undefined if there are none, e.g. from a proxy. */
export function problemText(problem) {
  return problem?.errors?.map(e => e.detail).join(" ") || problem?.detail;
}
