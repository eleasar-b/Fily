// Toasts: short messages in the bottom left corner of the main area, for the result of something the person
// just did that the page itself does not show. Plug-ins call window.fily.toast.

import { element } from "./dom.js";
import { icon } from "./icon.js";

const maxToasts = 3;
const successDuration = 5000;
const closePath = "M6 6l12 12M18 6 6 18";
const kinds = {
  success: "M5 12.5l4.5 4.5L19 7.5",
  error: "M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zM12 7.5v5M12 16h.01",
};

// In the page from the start: screen readers only announce changes of a live region that they already know.
const toasts = element("div", { className: "fy-toasts", ariaLive: "polite" });
document.body.append(toasts);

/**
 * Shows a toast; a success closes by itself, an error stays until the person closes it.
 * @param {string} message The finished sentence, as plain text.
 * @param {{ kind?: "success" | "error" }} [options] What it is about; a success by default.
 */
export function toast(message, { kind = "success" } = {}) {
  const shown = [...toasts.children];
  // The same message again takes the place of the first one, so it is announced again but not piled up.
  const same = shown.find(t => t.dataset.kind === kind && t.querySelector("span").textContent === message);
  if (same) {
    same.remove();
  } else if (shown.length >= maxToasts) {
    (shown.find(t => t.dataset.kind === "success") ?? shown[0]).remove();
  }

  const close = element("button", { className: "fy-btn fy-btn--ghost fy-btn--sm fy-btn--icon", type: "button", ariaLabel: "Close", title: "Close" }, icon(closePath));
  const node = element("div", { className: "fy-toast" }, icon(kinds[kind]), element("span", { textContent: message }), close);
  node.dataset.kind = kind;
  if (kind === "error") {
    node.role = "alert";
  }
  close.addEventListener("click", () => {
    const next = node.nextElementSibling ?? node.previousElementSibling;
    node.remove();
    next?.querySelector("button").focus();
  });
  if (kind === "success") {
    closeLater(node);
  }
  toasts.append(node);
}

/** Closes a toast after a while, but not while the person points at it or has the focus in it. */
function closeLater(node) {
  let timer;
  const start = () => {
    clearTimeout(timer);
    timer = setTimeout(() => {
      if (!node.matches(":hover, :focus-within")) {
        node.remove();
      }
    }, successDuration);
  };
  node.addEventListener("mouseleave", start);
  node.addEventListener("focusout", start);
  start();
}
