import { copyFile, mkdir, rm, stat } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const projectRoot = path.resolve(__dirname, "..");
const nodeModulesDir = path.join(projectRoot, "node_modules");
const targetLibDir = path.join(projectRoot, "wwwroot", "lib");

const assets = [
  {
    src: "bulma/css/bulma.min.css",
    dest: "bulma/bulma.min.css",
  },
  {
    src: "vue/dist/vue.esm-browser.js",
    dest: "vue/vue.esm-browser.js",
  },
  {
    src: "vue/dist/vue.esm-browser.prod.js",
    dest: "vue/vue.esm-browser.prod.js",
  },
  {
    src: "exifr/dist/lite.esm.mjs",
    dest: "exifr/lite.esm.mjs",
  },
  {
    src: "@fortawesome/fontawesome-free/css/all.min.css",
    dest: "fontawesome/css/all.min.css",
  },
  {
    src: "@fortawesome/fontawesome-free/webfonts/fa-solid-900.woff2",
    dest: "fontawesome/webfonts/fa-solid-900.woff2",
  },
  {
    src: "@fortawesome/fontawesome-free/webfonts/fa-regular-400.woff2",
    dest: "fontawesome/webfonts/fa-regular-400.woff2",
  },
  {
    src: "@fortawesome/fontawesome-free/webfonts/fa-brands-400.woff2",
    dest: "fontawesome/webfonts/fa-brands-400.woff2",
  },
];

async function syncLibs() {
  await rm(targetLibDir, { recursive: true, force: true });

  for (const asset of assets) {
    const srcPath = path.join(nodeModulesDir, asset.src);
    const destPath = path.join(targetLibDir, asset.dest);

    await mkdir(path.dirname(destPath), { recursive: true });
    await copyFile(srcPath, destPath);

    const { size } = await stat(destPath);
    const kib = (size / 1024).toFixed(1).padStart(6);
    console.log(`  copied ${kib} KiB -> wwwroot/lib/${asset.dest}`);
  }

  console.log(`Synced ${assets.length} vendor files into wwwroot/lib.`);
}

syncLibs().catch((error) => {
  console.error("Failed to sync vendor libraries:", error);
  process.exitCode = 1;
});
