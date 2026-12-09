import { test, expect } from "@playwright/test";
import { mockApi } from "./mockApi.js";

test("login golden path reaches the document library", async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem("papyrus.locale", "en"));
  await mockApi(page, { authenticated: false });
  await page.goto("/");
  await expect(page.locator(".auth-form")).toBeVisible({ timeout: 15000 });
  await page.getByLabel("Email address").fill("writer@example.test");
  await page.getByLabel("Password").fill("ExamplePass123");
  await page.getByRole("button", { name: "Enter your workspace" }).click();
  await expect(
    page.getByRole("heading", { name: "My documents" }),
  ).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Open Project proposal" }),
  ).toBeVisible();
});

test("skip link focuses main workspace content", async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem("papyrus.locale", "en"));
  await mockApi(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "My documents" })).toBeVisible(
    {
      timeout: 15000,
    },
  );
  const skip = page.getByRole("link", { name: "Skip to main content" });
  await skip.focus();
  await skip.press("Enter");
  await expect(page.locator("#workspace-main")).toBeFocused();
});

test("library and uploaded documents open the same custom editor in a new tab", async ({
  page,
  context,
}) => {
  await page.addInitScript(() => localStorage.setItem("papyrus.locale", "en"));
  await mockApi(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "My documents" })).toBeVisible(
    {
      timeout: 15000,
    },
  );

  const [existingTab] = await Promise.all([
    context.waitForEvent("page"),
    page.getByRole("button", { name: "Open Project proposal" }).click(),
  ]);
  await expect(existingTab.locator(".editor-header")).toBeVisible();
  await expect(existingTab.locator(".editor-title strong")).toHaveText(
    "Project proposal",
  );
  await expect(existingTab.getByRole("button", { name: "Save" })).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "My documents" }),
  ).toBeVisible();
  await existingTab.close();

  const fileChooserPromise = page.waitForEvent("filechooser");
  await page.locator(".file-tools button.secondary").click();
  const fileChooser = await fileChooserPromise;
  const [uploadedTab] = await Promise.all([
    context.waitForEvent("page"),
    fileChooser.setFiles({
      name: "Imported.txt",
      mimeType: "text/plain",
      buffer: Buffer.from("Header and body content"),
    }),
  ]);
  await expect(uploadedTab.locator(".editor-header")).toBeVisible();
  await expect(uploadedTab.locator(".editor-title strong")).toHaveText(
    "Imported file",
  );
  await expect(uploadedTab.getByRole("button", { name: "Save" })).toBeVisible();
  await expect(
    page.getByRole("heading", { name: "My documents" }),
  ).toBeVisible();

  await page.getByRole("button", { name: "New document" }).click();
  await page.getByLabel("Document title").fill("Fresh draft");
  const [createdTab] = await Promise.all([
    context.waitForEvent("page"),
    page.getByRole("button", { name: "Create document" }).click(),
  ]);
  await expect(createdTab.locator(".editor-header")).toBeVisible();
  await expect(createdTab.locator(".editor-title strong")).toHaveText(
    "Fresh draft",
  );
  await expect(
    page.getByRole("heading", { name: "My documents" }),
  ).toBeVisible();
});

test("a document deep link loads the editor shell in the same tab", async ({
  page,
}) => {
  await page.addInitScript(() => localStorage.setItem("papyrus.locale", "en"));
  await mockApi(page);
  await page.goto("/#/documents/11111111-1111-1111-1111-111111111111");
  await expect(page.locator(".editor-header")).toBeVisible({ timeout: 15000 });
  await expect(page.locator(".editor-title strong")).toHaveText(
    "Project proposal",
  );
  await expect(page.getByRole("button", { name: "Save" })).toBeVisible();
});
