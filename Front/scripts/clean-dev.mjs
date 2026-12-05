import { rmSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
for (const target of ["dist", join("node_modules", ".vite")]) {
  rmSync(join(root, target), { recursive: true, force: true });
}
console.log("Removed Front/dist and Vite cache (node_modules/.vite).");