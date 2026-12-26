import { html } from "lit";
import { icons } from "./icons.js";
import { icon } from "./svg-icon.js";

/** What is wrong with a name while it is still being typed, or null: only what no further typing could make right. */
export function typedProblem(name) {
  return /[/\\]/.test(name) ? "A name can’t contain / or \\." : null;
}

/** What to say below the field when the server refused a name. */
export function refusedProblem(error) {
  return error.status === 409 ? "This name is already taken. Choose another one." : error.message;
}

/** The line below the field; the field points to it with aria-describedby="problem". */
export function problemLine(problem) {
  return html`<span class="fy-help fy-field__problem" id="problem" role="alert">${problem ? html`${icon(icons.alert)}${problem}` : null}</span>`;
}
