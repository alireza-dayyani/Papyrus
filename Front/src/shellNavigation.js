import { openEditorTab } from "./editorEmbed.js";

/**
 * Open a workspace shell hash route in a new tab when possible (Vue editor chrome).
 * @returns {"new-tab"|"reserved"|"embedded"}
 */
export function openShellInNewTab(
  shellUrl,
  { launchTab = true, reservedTab = null, embed } = {},
) {
  if (!launchTab) {
    reservedTab?.close();
    embed();
    return "embedded";
  }
  if (reservedTab && !reservedTab.closed) {
    reservedTab.location.replace(shellUrl);
    return "reserved";
  }
  if (openEditorTab(shellUrl)) return "new-tab";
  embed();
  return "embedded";
}