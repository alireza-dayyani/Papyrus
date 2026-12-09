/** Playwright network stub for `/api/*` during UI tests. */
export async function mockApi(
  page,
  { authenticated = true, email = "writer@example.test" } = {},
) {
  const documents = [
    {
      id: "11111111-1111-1111-1111-111111111111",
      title: "Project proposal",
      version: 1,
      size: 4096,
      permission: "owner",
      createdAt: Date.parse("2026-10-20T12:00:00Z"),
      updatedAt: Date.parse("2026-10-30T12:00:00Z"),
    },
  ];
  const uploadedDocument = {
    id: "22222222-2222-2222-2222-222222222222",
    title: "Imported file",
    version: 1,
    size: 2048,
    permission: "owner",
    createdAt: Date.parse("2026-11-01T12:00:00Z"),
    updatedAt: Date.parse("2026-11-01T12:00:00Z"),
  };
  const createdDocument = {
    id: "33333333-3333-3333-3333-333333333333",
    title: "Fresh draft",
    version: 1,
    size: 512,
    permission: "owner",
    createdAt: Date.parse("2026-12-01T12:00:00Z"),
    updatedAt: Date.parse("2026-12-01T12:00:00Z"),
  };
  const allDocuments = [...documents, uploadedDocument, createdDocument];
  await page.context().route("**/*", async (route) => {
    if (!route.request().url().includes("/api/")) return route.continue();
    const path = new URL(route.request().url()).pathname.replace(
      /^.*\/api/,
      "",
    );
    const method = route.request().method();
    if (path === "/csrf")
      return route.fulfill({ json: { token: "playwright-csrf" } });
    if (path === "/account/me") {
      if (!authenticated)
        return route.fulfill({
          status: 401,
          contentType: "application/json",
          body: "{}",
        });
      return route.fulfill({
        json: { email, emailConfirmed: true, isAdmin: false },
      });
    }
    if (path === "/account/login" && method === "POST")
      return route.fulfill({
        json: { email, emailConfirmed: true, isAdmin: false },
      });
    let data = { items: [], total: 0, hasMore: false, page: 1 };
    if (path === "/library" || path.startsWith("/library?"))
      data = { items: documents, total: documents.length, hasMore: false };
    else if (path === "/documents/formats")
      return route.fulfill({
        json: {
          upload: ["docx"],
          download: ["docx"],
          maxUploadBytes: 10485760,
          maxDocumentBytes: 268435456,
        },
      });
    else if (path === "/documents/upload" && method === "POST")
      return route.fulfill({ json: uploadedDocument });
    else if (path === "/documents/" && method === "POST")
      return route.fulfill({ json: createdDocument });
    else if (path.endsWith("/access")) {
      const id = path.split("/").at(-2);
      data = allDocuments.find((document) => document.id === id) ?? null;
    } else if (path.endsWith("/snapshot")) {
      const id = path.split("/").at(-2);
      const metadata = allDocuments.find((document) => document.id === id);
      if (!metadata) return route.fulfill({ status: 404, json: {} });
      return route.fulfill({ json: { metadata, document: { body: [] } } });
    } else if (path === "/templates/" || path.startsWith("/templates/?"))
      data = { items: [], hasMore: false, total: 0 };
    else if (path === "/storage")
      data = {
        totalBytes: 4096,
        documentBytes: 4096,
        historyBytes: 0,
        resourceBytes: 0,
        artifactBytes: 0,
        resultBytes: 0,
        trashBytes: 0,
      };
    else if (path === "/retention/")
      data = { version: 1, enabled: false, days: 90, keepLatest: 10 };
    return route.fulfill({ json: data });
  });
}
