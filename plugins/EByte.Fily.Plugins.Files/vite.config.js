import { defineConfig } from "vite";

// Builds the Files app into wwwroot/index.js, which the Splicer SDK copies into the plug-in folder
// and the host serves at /apps/files/index.js.
export default defineConfig({
  build: {
    outDir: "wwwroot",
    emptyOutDir: true,
    lib: { entry: "ui/index.js", formats: ["es"], fileName: () => "index.js" },
  },
});
