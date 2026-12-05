import { defineConfig } from "vite";
import vue from "@vitejs/plugin-vue";

const apiTarget = process.env.PAPYRUS_API_URL || "http://127.0.0.1:5080";

function apiProxy() {
  return {
    target: apiTarget,
    changeOrigin: true,
    secure: false,
    configure(proxy) {
      proxy.on("error", (_error, _req, res) => {
        if (!res.headersSent) {
          res.writeHead(503, { "Content-Type": "application/json" });
          res.end(
            JSON.stringify({
              title: "API unavailable",
              detail: `Start the Papyrus API on ${apiTarget} (dotnet run --project Back/Papyrus.Api.csproj).`,
              status: 503,
            }),
          );
        }
      });
    },
  };
}

export default defineConfig({
  plugins: [vue()],
  server: {
    port: 5173,
    strictPort: true,
    watch: { ignored: /[\\/]public[\\/]editor[\\/]\.stage(?:[\\/]|$)/ },
    proxy: { "/api": apiProxy() },
  },
  preview: { port: 4173, proxy: { "/api": apiProxy() } },
});