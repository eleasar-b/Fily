// Administration > API: Fily's HTTP API, with the plug-ins loaded now, in Swagger UI. Swagger UI runs
// in a frame (viewer.html), so its styles and scripts stay out of the shell. Only administrators see
// the page; the API checks again.

const apiIcon = "M8 6l-6 6 6 6M16 6l6 6-6 6M14 4l-4 16";
const documentUrl = "/api/apidocs/openapi.json";

const pageStyles = new CSSStyleSheet();
pageStyles.replaceSync(`
  :host { display: flex; flex-direction: column; flex: 1; min-height: 0; }
  iframe { flex: 1; min-height: 480px; width: 100%; border: 1px solid var(--border); border-radius: var(--radius-lg); background: var(--surface-0); }
`);

function element(name, properties = {}, ...children) {
  const node = Object.assign(document.createElement(name), properties);
  node.append(...children);
  return node;
}

class ApiDocsPage extends HTMLElement {
  connectedCallback() {
    if (this.shadowRoot) {
      return;
    }

    this.attachShadow({ mode: "open" }).adoptedStyleSheets = [window.fily.styles, pageStyles];
    // Built for each request, so plug-ins loaded or unloaded since the last visit show up or go away.
    this.shadowRoot.append(element("div", { className: "fy fy-stack", style: "flex: 1; min-height: 0" },
      element("div", { className: "fy-shell__bar", style: "flex-wrap: wrap" },
        element("div", {},
          element("h1", { style: "margin: 0; font-size: 22px; line-height: 28px; font-weight: 600", textContent: "API" }),
          element("p", { className: "fy-help", style: "margin: 4px 0 0", textContent: "The HTTP API of this installation, with the plug-ins loaded now. Requests you try here run as you." })),
        element("a", { className: "fy-btn fy-btn--secondary", style: "text-decoration: none", href: documentUrl, download: "fily-openapi.json", textContent: "Download OpenAPI document" })),
      element("iframe", { src: "/apps/apidocs/viewer.html", title: "API reference" })));
  }
}

customElements.define("fily-api-docs", ApiDocsPage);

if (window.fily.user.isAdmin) {
  window.fily.registerNavigation({ path: "/admin/api", label: "API", icon: apiIcon, element: "fily-api-docs", section: "Administration" });
}
