// The theme of the web UI, chosen per browser: "light", "dark", or "system" (the default), which
// follows the system's setting. A plain script in the page's head, so the page never shows in the
// wrong theme first. Other tabs and the API page's frame follow a change through the storage event.

(() => {
  const darkQuery = matchMedia("(prefers-color-scheme: dark)");
  const apply = () => {
    const choice = localStorage.getItem("fily.theme");
    const dark = choice === "dark" || (choice !== "light" && darkQuery.matches);
    document.documentElement.setAttribute("data-theme", dark ? "dark" : "light");
  };
  darkQuery.addEventListener("change", apply);
  addEventListener("storage", e => {
    if (e.key === "fily.theme") {
      apply();
    }
  });
  // The shell's theme button changes the choice in this tab, where no storage event comes.
  addEventListener("fily:theme", apply);
  apply();
})();
