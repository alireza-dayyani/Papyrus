import { readFileSync, readdirSync, existsSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../public/editor", import.meta.url));
const indexPath = join(root, "index.html");
const assetPattern =
  /\.\/((?:papyrus|inkstone)-web-[a-f0-9]+(?:_bg\.wasm|\.js))/g;

function fail(message) {
  console.error(`[editor] ${message}`);
  console.error(
    "[editor] Rebuild with: npm run editor:build --prefix Front",
  );
  process.exit(1);
}

if (!existsSync(indexPath)) {
  console.warn(
    "[editor] No WASM bundle yet (public/editor/index.html missing). Document editing needs: npm run editor:build",
  );
  process.exit(0);
}

const html = readFileSync(indexPath, "utf8");
const files = new Set(
  readdirSync(root, { recursive: true }).map((name) =>
    String(name).replaceAll("\\", "/"),
  ),
);

for (const match of html.matchAll(assetPattern)) {
  const asset = match[1];
  if (!files.has(asset)) {
    fail(`index.html references ./${asset} but that file is not in public/editor/.`);
  }
}

if (!html.includes('id="inkstone_canvas"') && !html.includes('id="papyrus_canvas"')) {
  fail('index.html must declare the editor <canvas id="…"> element.');
}

if (!existsSync(join(root, "editor-host.js"))) {
  fail("public/editor/editor-host.js is missing. Run npm run editor-host:build.");
}

console.log("[editor] public/editor assets look consistent with index.html");