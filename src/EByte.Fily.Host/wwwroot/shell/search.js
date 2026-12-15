// The search field in the top bar. The results come from GET /api/search, which asks every plug-in's
// search provider (ISearchProvider).

import { icon } from "./icon.js";

const input = document.getElementById("search");
const list = document.getElementById("search-results");
let results = [];
let active = -1;
let controller = null;
let timer = 0;

function show(items, message) {
  results = items;
  active = -1;
  input.removeAttribute("aria-activedescendant");
  list.replaceChildren(...items.map((item, index) => {
    const li = document.createElement("li");
    li.id = `search-result-${index}`;
    li.setAttribute("role", "option");
    li.setAttribute("aria-selected", "false");
    const text = document.createElement("span");
    text.className = "fy-search__text";
    const label = document.createElement("span");
    label.className = "fy-search__label";
    label.textContent = item.title;
    li.title = item.title;
    const detail = document.createElement("span");
    detail.className = "fy-search__detail";
    detail.textContent = item.detail ?? "";
    text.append(label, detail);
    li.append(icon(item.icon), text);
    // mousedown, not click: the field must not lose focus and close the list first.
    li.addEventListener("mousedown", e => {
      e.preventDefault();
      open(index);
    });
    return li;
  }));
  if (message) {
    const li = document.createElement("li");
    li.className = "fy-search__empty";
    li.textContent = message;
    list.append(li);
  }
  list.hidden = items.length === 0 && !message;
  input.setAttribute("aria-expanded", String(!list.hidden));
}

function select(index) {
  list.children[active]?.setAttribute("aria-selected", "false");
  active = index;
  const li = list.children[active];
  li.setAttribute("aria-selected", "true");
  li.scrollIntoView({ block: "nearest" });
  input.setAttribute("aria-activedescendant", li.id);
}

function open(index) {
  const item = results[index];
  input.value = "";
  show([]);
  input.blur();
  if (item.downloadName) {
    const a = document.createElement("a");
    a.href = item.url;
    a.download = item.downloadName;
    a.click();
  } else {
    window.fily.navigate(item.url);
  }
}

async function search(text) {
  controller?.abort();
  if (text === "") {
    show([]);
    return;
  }
  controller = new AbortController();
  const signal = controller.signal;
  try {
    const response = await fetch(`/api/search?${new URLSearchParams({ q: text })}`, { signal });
    if (response.status === 401) {
      location.reload();
    }
    const items = response.ok ? await response.json() : [];
    show(items, items.length === 0 ? `Nothing found for “${text}”` : null);
  } catch (error) {
    if (!signal.aborted) {
      console.error(`Search: ${error}`);
    }
  }
}

input.addEventListener("input", () => {
  clearTimeout(timer);
  timer = setTimeout(() => search(input.value.trim()), 200);
});
input.addEventListener("focus", () => {
  if (input.value.trim() !== "") {
    search(input.value.trim());
  }
});
input.addEventListener("blur", () => {
  clearTimeout(timer);
  controller?.abort();
  show([]);
});
input.addEventListener("keydown", e => {
  if (e.key === "ArrowDown" && results.length > 0) {
    e.preventDefault();
    select((active + 1) % results.length);
  } else if (e.key === "ArrowUp" && results.length > 0) {
    e.preventDefault();
    select((active - 1 + results.length) % results.length);
  } else if (e.key === "Enter" && results.length > 0) {
    e.preventDefault();
    open(Math.max(active, 0));
  } else if (e.key === "Escape") {
    input.value = "";
    controller?.abort();
    show([]);
  }
});

// Ctrl+K (Cmd+K on macOS) jumps to the search field from anywhere, also from inside plug-ins.
const mac = /Mac|iPhone|iPad/.test(navigator.platform);
document.getElementById("search-shortcut").textContent = mac ? "⌘ K" : "Ctrl K";
document.addEventListener("keydown", e => {
  if (e.key.toLowerCase() === "k" && (mac ? e.metaKey : e.ctrlKey) && !e.altKey && !e.shiftKey) {
    e.preventDefault();
    input.focus();
    input.select();
  }
});
