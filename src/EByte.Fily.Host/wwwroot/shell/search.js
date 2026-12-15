// The search field in the top bar. The shell owns the field and the result list; plug-ins provide the
// results through window.fily.registerSearchProvider (see shell.js).

const providers = [];
const input = document.getElementById("search");
const list = document.getElementById("search-results");
let results = [];
let active = -1;
let controller = null;
let timer = 0;

/**
 * Adds a source of search results.
 * @param {(text: string, signal: AbortSignal) => Promise<Array<{ label: string, detail?: string, icon?: string, href: string, download?: string }>>} provider
 *   Returns what matches the text. href: the path to open, or the file to download when download (a file name) is set.
 *   icon: SVG path data (24x24).
 */
export function registerSearchProvider(provider) {
  providers.push(provider);
}

function show(items, message) {
  results = items;
  active = -1;
  input.removeAttribute("aria-activedescendant");
  list.replaceChildren(...items.map((item, index) => {
    const li = document.createElement("li");
    li.id = `search-result-${index}`;
    li.setAttribute("role", "option");
    li.setAttribute("aria-selected", "false");
    li.innerHTML = `<svg class="fy-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="${item.icon ?? ""}"/></svg><span class="fy-search__text"><span class="fy-search__label"></span><span class="fy-search__detail"></span></span>`;
    li.querySelector(".fy-search__label").textContent = item.label;
    li.querySelector(".fy-search__detail").textContent = item.detail ?? "";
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
  if (item.download !== undefined) {
    const a = document.createElement("a");
    a.href = item.href;
    a.download = item.download;
    a.click();
  } else {
    window.fily.navigate(item.href);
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
  // A provider that fails must not take the others' results down.
  const lists = await Promise.all(providers.map(provider => provider(text, signal).catch(error => {
    if (!signal.aborted) {
      console.error(`Search: ${error}`);
    }
    return [];
  })));
  if (!signal.aborted) {
    const items = lists.flat();
    show(items, items.length === 0 ? `Nothing found for “${text}”` : null);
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
