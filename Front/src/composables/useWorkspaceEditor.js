import { onBeforeUnmount, onMounted, ref, watch } from "vue";
import { api, previewPdf } from "../services/api.js";
import { locale, t, errorMessage } from "../i18n";

/** Hosted Rust editor: iframe URL, save bridge, and unsaved navigation guards. */
export function useWorkspaceEditor({ error, refresh, mode }) {
  const active = ref(null);
  const editorFrame = ref(null);
  const editorStatus = ref(t("openingDocument"));
  const editorFailed = ref(false);
  const editorDirty = ref(false);
  const editorSource = ref("");
  const editorPending = ref(false);

  const dialog = ref(null);
  const title = ref("");
  const dialogBusy = ref(false);
  const dialogError = ref("");
  const chosenTemplate = ref("");

  function canLeave() {
    return !editorDirty.value || window.confirm(t("leave"));
  }

  function open(document) {
    if (document.permission === "read") {
      previewPdf(
        `/documents/${document.id}/download?format=pdf&version=${document.version}`,
      ).catch((e) => (error.value = errorMessage(e)));
      return;
    }
    active.value = document;
    editorStatus.value = t("openingDocument");
    editorDirty.value = false;
    editorPending.value = false;
    editorFailed.value = false;
    editorSource.value = `/editor/index.html?id=${document.id}&lang=${locale.value}`;
    history.replaceState(null, "", `/#/documents/${document.id}`);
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
    try {
      const current = dialog.value;
      if (current.kind === "create") {
        const template = documentTemplates.find(
          (x) => x.metadata.id === chosenTemplate.value,
        );
        const document = await api(
          template ? `/templates/${template.metadata.id}/render` : "/documents/",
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
        onCreated(document);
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
      dialogBusy.value = false;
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
      event.source !== editorFrame.value?.contentWindow ||
      !event.data?.type?.startsWith("papyrus:")
    )
      return;
    const message = event.data;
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
      history.replaceState(null, "", `/#/documents/${message.document.id}`);
    } else if (message.type === "papyrus:error") {
      editorStatus.value = errorMessage({
        status: message.status,
        message: message.message,
        code: message.code,
        maxBytes: message.maxBytes,
      });
      editorFailed.value = true;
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
        editorPending.value ? "saving" : editorDirty.value ? "unsaved" : "saved",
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
  };
}