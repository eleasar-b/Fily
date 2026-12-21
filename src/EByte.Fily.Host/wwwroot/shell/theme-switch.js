// The theme button in the top bar: cycles this browser's theme through System, Light and Dark.
// theme.js applies the choice.

import { icon } from "./icon.js";

const choices = [
  { value: "system", label: "System", icon: "M3 5h18v11H3zM8 20h8M12 16v4" },
  { value: "light", label: "Light", icon: "M12 17a5 5 0 1 0 0-10 5 5 0 0 0 0 10zM12 1v2M12 21v2M4.2 4.2l1.4 1.4M18.4 18.4l1.4 1.4M1 12h2M21 12h2M4.2 19.8l1.4-1.4M18.4 5.6l1.4-1.4" },
  { value: "dark", label: "Dark", icon: "M21 12.8A9 9 0 1 1 11.2 3a7 7 0 0 0 9.8 9.8z" },
];
const button = document.getElementById("theme");

function current() {
  return choices.find(c => c.value === localStorage.getItem("fily.theme")) ?? choices[0];
}

function show() {
  const choice = current();
  const next = choices[(choices.indexOf(choice) + 1) % choices.length];
  button.replaceChildren(icon(choice.icon));
  button.title = `Theme: ${choice.label}. Switch to ${next.label}.`;
  button.ariaLabel = button.title;
}

button.addEventListener("click", () => {
  const choice = current();
  const next = choices[(choices.indexOf(choice) + 1) % choices.length];
  if (next.value === "system") {
    localStorage.removeItem("fily.theme");
  } else {
    localStorage.setItem("fily.theme", next.value);
  }
  dispatchEvent(new Event("fily:theme"));
  show();
});
// Another tab changed it.
addEventListener("storage", e => {
  if (e.key === "fily.theme") {
    show();
  }
});
show();
