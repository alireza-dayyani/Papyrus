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
}) {
  async function openFromHash() {
    const letterMatch = location.hash.match(
      /^#\/letters\/([a-f\d-]+)\/edit\?version=(\d+)$/i,
    );
    if (letterMatch) {
      studioView.value = "letters";
      const result = await api(
        `/letters/${letterMatch[1]}?version=${letterMatch[2]}`,
      );
      openLetterEditor(result.metadata);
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