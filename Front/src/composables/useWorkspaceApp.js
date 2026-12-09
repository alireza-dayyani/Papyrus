import { computed, onBeforeUnmount, onMounted, ref, watch } from "vue";
import { useLibrary } from "./useLibrary";
import { errorMessage, t } from "../i18n";
import { useWorkspaceSession } from "./useWorkspaceSession";
import { useWorkspaceEditor } from "./useWorkspaceEditor";
import { useWorkspaceChrome } from "./useWorkspaceChrome";
import { useWorkspaceTransfers } from "./useWorkspaceTransfers";
import { useWorkspaceRouting } from "./useWorkspaceRouting";

export function useWorkspaceApp() {
  const error = ref("");
  const search = ref("");
  const documentTemplates = ref([]);
  let searchTimer;

  const session = useWorkspaceSession({ error });
  const chrome = useWorkspaceChrome();

  const {
    documents,
    libraryMore,
    libraryTotal,
    loadingMore,
    refresh: reloadLibrary,
    loadMore: loadMoreLibrary,
    clearDocuments,
  } = useLibrary(documentTemplates);

  async function refresh() {
    await reloadLibrary(chrome.trashView.value, search.value);
  }

  const editor = useWorkspaceEditor({
    error,
    refresh,
    mode: session.mode,
  });

  const transfers = useWorkspaceTransfers({
    error,
    refresh,
    openDocument: (document, options) => editor.open(document, options),
  });

  function openLetterEditor(letter, options) {
    chrome.openLetterEditor(letter, {
      onPopupBlocked: () => (error.value = t("editorPopupBlocked")),
      ...options,
    });
  }

  const routing = useWorkspaceRouting({
    error,
    user: session.user,
    openDocument: (document) => editor.open(document, { launchTab: false }),
    openLetterEditor,
    showStudio: chrome.showStudio,
    showAdministration: chrome.showAdministration,
    adminView: chrome.adminView,
    studioView: chrome.studioView,
    openPasswordReset: session.openReset,
    confirmEmail: session.confirmEmail,
  });

  async function afterAuth() {
    await refresh();
    await routing.openFromHash();
  }

  const visible = computed(() => documents.value);
  const greeting = computed(() => chrome.greeting(session.user.value?.email));

  function showDocuments(trash = false) {
    chrome.showDocuments(trash);
    refresh().catch((e) => (error.value = errorMessage(e)));
  }

  function closeLetterEditor(letter) {
    const tab = chrome.closeLetterEditor(letter);
    chrome.showStudio(tab);
    chrome.studioPanel.value?.resumeLetter(letter);
  }

  async function openStudioDocument(document, options) {
    chrome.studioView.value = "";
    await refresh();
    editor.open(document, options);
  }

  async function syncSession() {
    const account = await session.syncSession();
    if (!account.isAdmin) chrome.closeAdministration();
  }

  function closeStudio() {
    chrome.closeStudio();
    refresh();
  }

  async function loadMoreDocuments() {
    try {
      await loadMoreLibrary(chrome.trashView.value, search.value);
    } catch (e) {
      error.value = errorMessage(e);
    }
  }

  async function authenticate() {
    await session.authenticate(afterAuth);
  }

  async function logout() {
    if (
      !editor.canLeave() ||
      (chrome.studioPanel.value && !chrome.studioPanel.value.canLeave())
    )
      return;
    await session.logout(async () => {
      search.value = "";
      clearDocuments();
      chrome.trashView.value = false;
      chrome.historyDocument.value = null;
      chrome.librarySettings.value = false;
      chrome.shareDocument.value = null;
      chrome.reviewInbox.value = false;
      chrome.automationPanel.value = false;
      editor.active.value = null;
      chrome.adminView.value = false;
      chrome.studioView.value = "";
      chrome.studioStarted.value = false;
      history.replaceState(null, "", "/");
    });
  }

  function submitDialog() {
    return editor.submitDialog({
      documentTemplates: documentTemplates.value,
      onCreated: (document, options) => editor.open(document, options),
    });
  }

  watch(search, () => {
    clearTimeout(searchTimer);
    if (!session.user.value) return;
    searchTimer = setTimeout(
      () => refresh().catch((e) => (error.value = errorMessage(e))),
      250,
    );
  });

  onMounted(() => {
    session.initialize(afterAuth);
  });

  onBeforeUnmount(() => {
    clearTimeout(searchTimer);
  });

  return {
    activeLetter: chrome.activeLetter,
    selectedLetterId: chrome.selectedLetterId,
    adminView: chrome.adminView,
    studioView: chrome.studioView,
    studioPanel: chrome.studioPanel,
    studioStarted: chrome.studioStarted,
    studioTab: chrome.studioTab,
    documentTemplates,
    chosenTemplate: editor.chosenTemplate,
    historyDocument: chrome.historyDocument,
    librarySettings: chrome.librarySettings,
    shareDocument: chrome.shareDocument,
    reviewInbox: chrome.reviewInbox,
    automationPanel: chrome.automationPanel,
    trashView: chrome.trashView,
    fileInput: transfers.fileInput,
    uploading: transfers.uploading,
    downloading: transfers.downloading,
    downloadFormat: transfers.downloadFormat,
    user: session.user,
    loading: session.loading,
    busy: session.busy,
    error,
    mode: session.mode,
    email: session.email,
    password: session.password,
    resetToken: session.resetToken,
    authNotice: session.authNotice,
    editorConflict: editor.editorConflict,
    editorReloadKey: editor.editorReloadKey,
    reloadEditorFromServer: editor.reloadEditorFromServer,
    search,
    active: editor.active,
    editorFrame: editor.editorFrame,
    editorStatus: editor.editorStatus,
    editorFailed: editor.editorFailed,
    editorDirty: editor.editorDirty,
    dialog: editor.dialog,
    title: editor.title,
    dialogBusy: editor.dialogBusy,
    dialogError: editor.dialogError,
    editorSource: editor.editorSource,
    editorPending: editor.editorPending,
    documents,
    libraryMore,
    libraryTotal,
    loadingMore,
    sectionTitle: chrome.sectionTitle,
    uploadLimit: transfers.uploadLimit,
    visible,
    greeting,
    today: chrome.today,
    studioNavigated: chrome.studioNavigated,
    refresh,
    showDocuments,
    openLetterEditor,
    closeLetterEditor,
    recoverDocument: transfers.recoverDocument,
    showStudio: chrome.showStudio,
    closeStudio,
    openStudioDocument,
    syncSession,
    showAdministration: chrome.showAdministration,
    closeAdministration: chrome.closeAdministration,
    loadMoreDocuments,
    date: chrome.date,
    size: chrome.size,
    upload: transfers.upload,
    download: transfers.download,
    authenticate,
    logout,
    open: editor.open,
    closeEditor: editor.closeEditor,
    showDialog: editor.showDialog,
    submitDialog,
    requestSave: editor.requestSave,
  };
}
