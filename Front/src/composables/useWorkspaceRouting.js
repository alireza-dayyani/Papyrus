import { api } from "../services/api.js";
import { t } from "../i18n";

/** Hash-based deep links into documents, studio, and letter editor. */
export function useWorkspaceRouting({
  error,
  user,
  openDocument,
  openLetterEditor,
  showStudio,
  showAdministration,
  adminView,
  studioView,
  openPasswordReset,
  confirmEmail,
}) {
  async function openFromHash() {
    const resetMatch = location.hash.match(
      /^#\/reset-password\?email=([^&]+)&token=(.+)$/i,
    );
    if (resetMatch) {
      openPasswordReset(
        decodeURIComponent(resetMatch[1]),
        decodeURIComponent(resetMatch[2]),
      );
      return;
    }
    const confirmMatch = location.hash.match(
      /^#\/confirm-email\?userId=([^&]+)&token=(.+)$/i,
    );
    if (confirmMatch) {
      await confirmEmail(
        decodeURIComponent(confirmMatch[1]),
        decodeURIComponent(confirmMatch[2]),
      );
      return;
    }
    const letterMatch = location.hash.match(
      /^#\/letters\/([a-f\d-]+)\/edit\?version=(\d+)$/i,
    );
    if (letterMatch) {
      studioView.value = "letters";
      const result = await api(
        `/letters/${letterMatch[1]}?version=${letterMatch[2]}`,
      );
      openLetterEditor(result.metadata, { launchTab: false });
      return;
    }
    if (location.hash === "#/letters" || location.hash === "#/templates") {
      showStudio(location.hash.slice(2));
      return;
    }
    if (location.hash === "#/admin" && user.value?.isAdmin) {
      adminView.value = true;
      return;
    }
    const match = location.hash.match(/^#\/documents\/([a-f\d-]+)$/i);
    if (!match) return;
    const document = await api(`/documents/${match[1]}/access`);
    if (document) openDocument(document);
    else {
      error.value = t("unavailable");
      history.replaceState(null, "", "/");
    }
  }

  return { openFromHash };
}