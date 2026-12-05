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
  await expect(page.getByRole("heading", { name: "My documents" })).toBeVisible();
  await expect(
    page.getByRole("button", { name: "Open Project proposal" }),
  ).toBeVisible();
});

test("skip link focuses main workspace content", async ({ page }) => {
  await page.addInitScript(() => localStorage.setItem("papyrus.locale", "en"));
  await mockApi(page);
  await page.goto("/");
  await expect(page.getByRole("heading", { name: "My documents" })).toBeVisible({
    timeout: 15000,
  });
  const skip = page.getByRole("link", { name: "Skip to main content" });
  await skip.focus();
  await skip.press("Enter");
  await expect(page.locator("#workspace-main")).toBeFocused();
});