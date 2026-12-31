import { defineConfig } from "vite";

// Builds the shell page into wwwroot/index.js and Swagger UI into wwwroot/viewer.js and viewer.css;
// public/viewer.html, the page the shell shows in a frame, is copied as it is. The Splicer SDK copies
// wwwroot into the plug-in folder and the host serves it at /apps/ebyte.fily.apidocs/.
export default defineConfig({
  build: {
    outDir: "wwwroot",
    emptyOutDir: true,
    lib: {
      entry: { index: "ui/index.js", viewer: "ui/viewer.js" },
      formats: ["es"],
      fileName: (format, entryName) => `${entryName}.js`,
      cssFileName: "viewer",
    },
  },
});
