import { computed, ref } from "vue";
import { language, t } from "../i18n";
import { openShellInNewTab } from "../shellNavigation.js";

/** Workspace sections: library, studio, administration, and letters overlay. */
export function useWorkspaceChrome() {
  const activeLetter = ref(null);
  const selectedLetterId = ref("");
  const adminView = ref(false);
  const studioView = ref("");
  const studioPanel = ref(null);
  const studioStarted = ref(false);
  const studioTab = ref("letters");
  const trashView = ref(false);
  const historyDocument = ref(null);
  const librarySettings = ref(false);
  const shareDocument = ref(null);
  const reviewInbox = ref(false);
  const automationPanel = ref(false);

  const sectionTitle = computed(() =>
    adminView.value
      ? t("administration")
      : studioView.value
        ? t("studio." + studioTab.value)
        : t(trashView.value ? "trash" : "myDocuments"),
  );

  function studioNavigated(tab) {
    studioTab.value = tab;
    if (studioView.value) studioView.value = tab;
  }

  function embedLetter(letter) {
    activeLetter.value = letter;
    history.replaceState(
      null,
      "",
      `/#/letters/${letter.id}/edit?version=${letter.version}`,
    );
  }

  /** Open the letter editor shell in a new tab (same custom header as library documents). */
  function openLetterEditor(
    letter,
    { launchTab = true, reservedTab = null, onPopupBlocked } = {},
  ) {
    const url = `/#/letters/${letter.id}/edit?version=${letter.version}`;
    const outcome = openShellInNewTab(url, {
      launchTab,
      reservedTab,
      embed: () => embedLetter(letter),
    });
    if (outcome === "embedded" && launchTab && onPopupBlocked) {
      onPopupBlocked();
    }
  }

  function closeLetterEditor(letter) {
    activeLetter.value = null;
    selectedLetterId.value = letter.id;
    return "letters";
  }

  function showStudio(tab) {
    adminView.value = false;
    studioStarted.value = true;
    studioTab.value = tab;
    studioView.value = tab;
    history.replaceState(null, "", `/#/${tab}`);
  }

  function closeStudio() {
    studioView.value = "";
    history.replaceState(null, "", "/");
  }

  function showDocuments(trash = false) {
    adminView.value = false;
    studioView.value = "";
    trashView.value = trash;
    history.replaceState(null, "", "/");
  }

  function showAdministration() {
    studioView.value = "";
    adminView.value = true;
    history.replaceState(null, "", "/#/admin");
  }

  function closeAdministration() {
    adminView.value = false;
    history.replaceState(null, "", "/");
  }

  const greeting = (email) => email?.split("@")[0] || t("writer");

  const today = computed(() =>
    new Intl.DateTimeFormat(language.value.tag, {
      weekday: "long",
      month: "long",
      day: "numeric",
    }).format(new Date()),
  );

  const date = (timestamp) =>
    new Intl.DateTimeFormat(language.value.tag, {
      month: "short",
      day: "numeric",
      hour: "numeric",
      minute: "2-digit",
    }).format(timestamp);

  const size = (bytes) =>
    bytes
      ? t("kb", {
          value: new Intl.NumberFormat(language.value.tag).format(
            Math.max(1, Math.round(bytes / 1024)),
          ),
        })
      : t("new");

  return {
    activeLetter,
    selectedLetterId,
    adminView,
    studioView,
    studioPanel,
    studioStarted,
    studioTab,
    trashView,
    historyDocument,
    librarySettings,
    shareDocument,
    reviewInbox,
    automationPanel,
    sectionTitle,
    studioNavigated,
    openLetterEditor,
    closeLetterEditor,
    showStudio,
    closeStudio,
    showDocuments,
    showAdministration,
    closeAdministration,
    greeting,
    today,
    date,
    size,
  };
}