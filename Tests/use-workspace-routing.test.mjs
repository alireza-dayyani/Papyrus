import { readFileSync } from "node:fs";
import vm from "node:vm";
import test from "node:test";
import assert from "node:assert/strict";

const source = readFileSync(
  new URL("../Front/src/composables/useWorkspaceRouting.js", import.meta.url),
  "utf8",
)
  .replace(/^import .*$/gm, "")
  .replace(/^export /gm, "");

test("hash routes open password reset and email confirmation", async () => {
  const calls = [];
  const error = { value: "" };
  const user = { value: { isAdmin: true } };
  const adminView = { value: false };
  const studioView = { value: "" };
  const sandbox = {
    error,
    user,
    adminView,
    studioView,
    location: { hash: "#/reset-password?email=writer%40example.test&token=abc" },
    history: { replaceState() {} },
    calls,
    openDocument() {
      calls.push("open");
    },
    openLetterEditor() {},
    showStudio() {},
    showAdministration() {},
    openPasswordReset(email, token) {
      calls.push(["reset", email, token]);
    },
    confirmEmail(userId, token) {
      calls.push(["confirm", userId, token]);
      return Promise.resolve();
    },
    api: async () => null,
    t: (key) => key,
  };
  vm.runInNewContext(
    `${source}\nthis.routing = useWorkspaceRouting({ error, user, openDocument, openLetterEditor, showStudio, showAdministration, adminView, studioView, openPasswordReset, confirmEmail });`,
    sandbox,
  );
  await sandbox.routing.openFromHash();
  assert.deepEqual(calls[0], ["reset", "writer@example.test", "abc"]);
});

test("hash routes studio and document paths", async () => {
  const calls = [];
  const error = { value: "" };
  const user = { value: { isAdmin: true } };
  const adminView = { value: false };
  const studioView = { value: "" };
  const sandbox = {
    error,
    user,
    adminView,
    studioView,
    location: { hash: "#/letters" },
    history: { replaceState() {} },
    calls,
    openDocument() {
      calls.push("open");
    },
    openLetterEditor() {},
    showStudio(tab) {
      calls.push(["studio", tab]);
    },
    showAdministration() {},
    openPasswordReset() {},
    confirmEmail: async () => {},
    api: async (path) => {
      calls.push(["api", path]);
      return { id: "d1" };
    },
    t: (key) => key,
  };
  vm.runInNewContext(
    `${source}\nthis.routing = useWorkspaceRouting({ error, user, openDocument, openLetterEditor, showStudio, showAdministration, adminView, studioView, openPasswordReset, confirmEmail });`,
    sandbox,
  );
  await sandbox.routing.openFromHash();
  assert.deepEqual(calls[0], ["studio", "letters"]);
  sandbox.location.hash = "#/documents/11111111-1111-1111-1111-111111111111";
  await sandbox.routing.openFromHash();
  assert.ok(calls.includes("open"));
});