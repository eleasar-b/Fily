// Swagger UI for the OpenAPI document of Fily, in the frame of the API page (viewer.html).
import SwaggerUIBundle from "swagger-ui-dist/swagger-ui-es-bundle.js";
import "swagger-ui-dist/swagger-ui.css";
import "./viewer.css";

// The shell's theme for this browser (see /shell/theme.js): "light", "dark", or the system's setting.
const darkQuery = matchMedia("(prefers-color-scheme: dark)");
const applyTheme = () => {
  const choice = localStorage.getItem("fily.theme");
  document.documentElement.classList.toggle("dark", choice === "dark" || (choice !== "light" && darkQuery.matches));
};
darkQuery.addEventListener("change", applyTheme);
addEventListener("storage", e => {
  if (e.key === "fily.theme") {
    applyTheme();
  }
});
applyTheme();

SwaggerUIBundle({
  url: "/api/ebyte.fily.apidocs/openapi.json",
  dom_id: "#swagger",
  // No badge from validator.swagger.io: the document stays inside the installation.
  validatorUrl: null,
  filter: true,
  displayRequestDuration: true,
  defaultModelsExpandDepth: 0,
  docExpansion: "list",
});
