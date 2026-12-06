/** iframe sandbox allowlist for the Rust editor (document + letter shells). */
export const EDITOR_IFRAME_SANDBOX =
  "allow-scripts allow-same-origin allow-downloads allow-popups allow-modals";

/** URL of the fullscreen WASM editor for a library document. */
export function editorDocumentUrl(document, { lang, reload, webgl = false } = {}) {
  const params = new URLSearchParams({ id: document.id });
  if (lang) params.set("lang", lang);
  if (reload) params.set("r", String(reload));
  if (webgl) params.set("webgl", "");
  return `/editor/index.html?${params}`;
}

/** URL of the fullscreen WASM editor for a letter working copy. */
export function editorLetterUrl(letter, { version, lang, webgl = false } = {}) {
  const params = new URLSearchParams({
    letter: letter.id,
    version: String(version ?? letter.version),
  });
  if (lang) params.set("lang", lang);
  if (webgl) params.set("webgl", "");
  return `/editor/index.html?${params}`;
}

/** Open the editor in a dedicated tab (Wordcraft-style chrome, not the library shell). */
export function openEditorTab(url) {
  const tab = window.open(url, "_blank", "noopener,noreferrer");
  if (tab) tab.opener = null;
  return tab || null;
}