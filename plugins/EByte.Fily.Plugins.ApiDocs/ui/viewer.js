// Swagger UI for the OpenAPI document of Fily, in the frame of the API page (viewer.html).
import SwaggerUIBundle from "swagger-ui-dist/swagger-ui-es-bundle.js";
import "swagger-ui-dist/swagger-ui.css";
import "./viewer.css";

// Follow the system's light or dark setting, like the shell.
const darkQuery = matchMedia("(prefers-color-scheme: dark)");
const applyTheme = () => document.documentElement.classList.toggle("dark", darkQuery.matches);
darkQuery.addEventListener("change", applyTheme);
applyTheme();

SwaggerUIBundle({
  url: "/api/apidocs/openapi.json",
  dom_id: "#swagger",
  // No badge from validator.swagger.io: the document stays inside the installation.
  validatorUrl: null,
  filter: true,
  displayRequestDuration: true,
  defaultModelsExpandDepth: 0,
  docExpansion: "list",
});
