import { onBeforeUnmount, onMounted, ref, watch } from "vue";
import { api, previewPdf } from "../services/api.js";
import { editorDocumentUrl, reserveEditorTab } from "../editorEmbed.js";
import { openShellInNewTab } from "../shellNavigation.js";
import { locale, t, errorMessage } from "../i18n";

/** Hosted Rust editor: dedicated tab by default, iframe fallback when pop-ups are blocked. */
export function useWorkspaceEditor({ error, refresh, mode }) {
  const active = ref(null);
  const editorFrame = ref(null);
  const editorStatus = ref(t("openingDocument"));
  const editorFailed = ref(false);
  const editorDirty = ref(false);
  const editorSource = ref("");
  const editorPending = ref(false);
  const editorConflict = ref(false);
  const editorReloadKey = ref(0);

  const dialog = ref(null);
  const title = ref("");
  const dialogBusy = ref(false);
  const dialogError = ref("");
  const chosenTemplate = ref("");

  function canLeave() {
    return !editorDirty.value || window.confirm(t("leave"));
  }

  function openEmbedded(document) {
    active.value = document;
    editorStatus.value = t("openingDocument");
    editorDirty.value = false;
    editorPending.value = false;
    editorFailed.value = false;
    editorConflict.value = false;
    editorReloadKey.value++;
    editorSource.value = editorDocumentUrl(document, {
      lang: locale.value,
      reload: editorReloadKey.value,
    });
    history.replaceState(null, "", `/#/documents/${document.id}`);
  }

  function open(document, { launchTab = true, reservedTab = null } = {}) {
    if (document.permission === "read") {
      reservedTab?.close();
      previewPdf(
        `/documents/${document.id}/download?format=pdf&version=${document.version}`,
      ).catch((e) => (error.value = errorMessage(e)));
      return;
    }
    error.value = "";
    const url = `/#/documents/${document.id}`;
    const outcome = openShellInNewTab(url, {
      launchTab,
      reservedTab,
      embed: () => openEmbedded(document),
    });
    if (outcome === "embedded" && launchTab) {
      error.value = t("editorPopupBlocked");
    }
  }

  async function closeEditor() {
    if (!canLeave()) return;
    active.value = null;
    history.replaceState(null, "", "/");
    try {
      await refresh();
    } catch (e) {
      error.value = errorMessage(e, mode.value);
    }
  }

  function showDialog(kind, document = null) {
    dialog.value = { kind, document };
    title.value = document?.title || "";
    chosenTemplate.value = "";
    dialogError.value = "";
  }

  async function submitDialog({ documentTemplates, onCreated }) {
    dialogBusy.value = true;
    dialogError.value = "";
    let reservedTab = null;
    try {
      const current = dialog.value;
      if (current.kind === "create") {
        reservedTab = reserveEditorTab();
        const template = documentTemplates.find(
          (x) => x.metadata.id === chosenTemplate.value,
        );
        const document = await api(
          template
            ? `/templates/${template.metadata.id}/render`
            : "/documents/",
          {
            method: "POST",
            body: template
              ? {
                  title: title.value,
                  version: template.metadata.version,
                  values: {},
                }
              : { title: title.value },
          },
        );
        dialog.value = null;
        onCreated(document, { reservedTab });
        reservedTab = null;
      } else if (current.kind === "rename") {
        await api("/documents/" + current.document.id, {
          method: "PATCH",
          body: { title: title.value, version: current.document.version },
        });
        dialog.value = null;
        await refresh();
      } else {
        await api(
          `/documents/${current.document.id}?version=${current.document.version}`,
          { method: "DELETE" },
        );
        dialog.value = null;
        await refresh();
      }
    } catch (e) {
      dialogError.value = errorMessage(e);
    } finally {
      if (reservedTab && !reservedTab.closed) reservedTab.close();
      dialogBusy.value = false;
    }
  }

  async function reloadEditorFromServer() {
    if (!active.value) return;
    error.value = "";
    try {
      const snapshot = await api(`/documents/${active.value.id}/snapshot`);
      active.value = { ...active.value, ...snapshot.metadata };
      editorFailed.value = false;
      editorConflict.value = false;
      editorDirty.value = false;
      editorPending.value = false;
      editorStatus.value = t("saved");
      editorReloadKey.value++;
      editorSource.value = editorDocumentUrl(active.value, {
        lang: locale.value,
        reload: editorReloadKey.value,
      });
    } catch (e) {
      error.value = errorMessage(e);
    }
  }

  function requestSave() {
    editorFrame.value?.contentWindow?.postMessage(
      { type: "papyrus:save-request" },
      location.origin,
    );
  }

  function editorMessage(event) {
    if (
      event.origin !== location.origin ||
      !event.data?.type?.startsWith("papyrus:")
    )
      return;
    const message = event.data;
    if (message.type === "papyrus:saved" && message.document?.id) {
      refresh().catch((e) => (error.value = errorMessage(e)));
    }
    if (active.value && event.source !== editorFrame.value?.contentWindow)
      return;
    if (!active.value) return;
    if (message.type === "papyrus:state") {
      editorPending.value = message.pending;
      editorDirty.value = message.dirty || message.pending;
      if (!editorFailed.value)
        editorStatus.value = message.pending
          ? t("saving")
          : message.dirty
            ? t("unsaved")
            : t("saved");
    } else if (message.type === "papyrus:saved") {
      active.value = { ...active.value, ...message.document };
      editorStatus.value = t("saved");
      editorFailed.value = false;
      editorConflict.value = false;
      history.replaceState(null, "", `/#/documents/${message.document.id}`);
    } else if (message.type === "papyrus:error") {
      const conflict =
        message.status === 409 || message.code === "document_version_conflict";
      editorStatus.value = errorMessage({
        status: message.status,
        message: message.message,
        code: message.code,
        maxBytes: message.maxBytes,
      });
      editorFailed.value = true;
      editorConflict.value = conflict;
    } else if (message.type === "papyrus:ready") {
      if (message.document)
        active.value = { ...active.value, ...message.document };
      editorStatus.value = t("saved");
    }
  }

  function unload(event) {
    if (editorDirty.value) {
      event.preventDefault();
      event.returnValue = "";
    }
  }

  watch(locale, () => {
    if (!editorFailed.value)
      editorStatus.value = t(
        editorPending.value
          ? "saving"
          : editorDirty.value
            ? "unsaved"
            : "saved",
      );
  });

  onMounted(() => {
    window.addEventListener("message", editorMessage);
    window.addEventListener("beforeunload", unload);
  });

  onBeforeUnmount(() => {
    window.removeEventListener("message", editorMessage);
    window.removeEventListener("beforeunload", unload);
  });

  return {
    active,
    editorFrame,
    editorStatus,
    editorFailed,
    editorDirty,
    editorSource,
    editorPending,
    editorConflict,
    editorReloadKey,
    dialog,
    title,
    dialogBusy,
    dialogError,
    chosenTemplate,
    canLeave,
    open,
    closeEditor,
    showDialog,
    submitDialog,
    requestSave,
    reloadEditorFromServer,
  };
}
