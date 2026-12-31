import { defineConfig } from "vite";

// Builds the Files app into wwwroot/index.js and the public share page into wwwroot/share.js, which
// the Splicer SDK copies into the plug-in folder and the host serves at /apps/ebyte.fily.files/.
export default defineConfig({
  build: {
    outDir: "wwwroot",
    emptyOutDir: true,
    lib: { entry: { index: "ui/index.js", share: "ui/share.js" }, formats: ["es"], fileName: (format, entryName) => `${entryName}.js` },
  },
});
