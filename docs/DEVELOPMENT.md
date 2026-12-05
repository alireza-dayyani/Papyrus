# Development guide (Phase 7)

Conventions for contributors. Workflow and PR expectations: [CONTRIBUTING.md](../CONTRIBUTING.md).

## Repository layout

| Directory | Stack | Primary entry |
| --- | --- | --- |
| `Back/` | ASP.NET Core 10 | `Program.cs`, `Papyrus.Api.csproj` |
| `Front/` | Vue 3 + Vite | `src/main.js`, `src/App.vue` |
| `Application/` | Rust workspace | `Cargo.toml`, `crates/` |
| `Tests/` | xUnit, Node test runner, Python smokes | `Papyrus.Api.Tests/` |

## Backend

- **Modular monolith:** minimal APIs in `Back/Services/*Endpoints.cs`; cross-cutting behavior in `HttpPipeline.cs`; `Program.cs` wires DI and routes only.
- **Data:** `AppDbContext` + entities in `Back/Data/`; API records/DTOs live beside endpoints; revision indexing and retention run in `StoredDocumentSavePipeline`.
- **Async:** every endpoint handler uses `async`/`await`.
- **Document privacy:** verify owner (or grant) and version on every read/write/export path you touch.

Converter output is copied to **`papyrus-cli`** next to the API build (`Papyrus.Api.csproj` builds `inkstone-cli` then renames for product branding).

## Frontend

- **Vue 3 Composition API** only; route-level views under `Front/src/views/`.
- **Workspace state:** `useWorkspaceApp` composes `useWorkspaceSession`, `useWorkspaceEditor`, `useWorkspaceChrome`, `useWorkspaceTransfers`, and `useWorkspaceRouting`; child components use `useWorkspace()` (`provide` / `inject`).
- **Studio state:** composables under `Front/src/composables/useStudio*.js`.
- **HTTP:** `Front/src/services/api.js` and `httpCore.js` (CSRF, account header) — no ad hoc `fetch` in `.vue` files.
- **Library lists:** server-side pagination via `/api/library` from `useLibrary`.

Editor bridge code (`editor-host`, `papyrus:` protocol) must preserve origin checks documented in `docs/SECURITY_MODEL.md`.

### Running the stack

- **`dotnet run --project Back/Papyrus.Api.csproj`** (Development): builds `editor-host`, starts the Rust converter, launches **Vite** on `http://127.0.0.1:5173/`, and opens the browser. The UI proxies `/api` to `http://localhost:5080`.
- **WASM editor bundle:** `npm run editor:build --prefix Front` (Trunk → `Front/public/editor/`). Required once before document tabs work. Optional on every API build: `dotnet build -p:BuildWasmEditor=true`.

### DOCX open path (library → editor tab)

1. Upload or create → `useWorkspaceTransfers` / `useWorkspaceEditor.submitDialog` → `POST /api/documents/upload` or `POST /api/documents/`.
2. `useWorkspaceEditor.open` → `openEditorTab(/editor/index.html?id=…)` (fallback iframe if pop-ups blocked).
3. Editor tab: `editor-host.js` → `GET /api/account/me`, `GET /api/documents/{id}/snapshot` → WASM `papyrus-web` shell (Rust `cloud::load`).
4. Saves: WASM → `papyrusHost.save` → `PUT /api/documents/{id}/content`; library tab hears `papyrus:saved` on `window.opener`.

## Engine (`Application/`)

- Treat as **upstream WordCraft** with a thin Papyrus overlay (hosted build, `cloud.rs` host naming).
- Avoid drive-by renames of `inkstone-*` crates unless the rebrand plan explicitly approves it.
- Before engine commits: `cargo check --workspace --locked` in `Application/`.
- Full engine CI (`cargo xtask ci`) is documented in README; not every contributor machine runs it — see P0-2 in `docs/IMPROVEMENT_ROADMAP.md`.

## Studio composables

`Front/src/composables/` separates workspace navigation from letter/template studio state. Prefer extending existing composables over duplicating fetch/save logic in views (see `docs/ARCHITECTURE_QUALITY.md` AQ-F2).

## Tests

See [TESTING.md](TESTING.md). Match new behavior with the smallest test at the right layer:

- Authorization / API contracts → `Tests/Papyrus.Api.Tests`
- HTTP client / locales / editor bridge → `Tests/*.test.mjs`
- Conversion and protocol → Python smokes in `Tests/`

## Docs

When changing user-visible behavior, update README or the relevant `Back/*.md` / `docs/*.md` in the **same PR**. Do not invent performance SLAs; link to measured baselines in `docs/PERFORMANCE_BASELINE.md` when relevant.