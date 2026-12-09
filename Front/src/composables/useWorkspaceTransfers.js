import { computed, ref } from "vue";
import { api } from "../services/api.js";
import { language, t, errorMessage } from "../i18n";
import { maxUploadBytes, updateFileLimits } from "../fileLimits";
import { reserveEditorTab } from "../editorEmbed.js";

const UPLOAD_EXTENSIONS = ["docx", "odt", "rtf", "txt", "md", "json"];

/** Library uploads and revision downloads. */
export function useWorkspaceTransfers({ error, refresh, openDocument }) {
  const fileInput = ref(null);
  const uploading = ref(false);
  const downloading = ref(false);
  const downloadFormat = ref("docx");

  const uploadLimit = computed(() =>
    new Intl.NumberFormat(language.value.tag).format(
      maxUploadBytes.value / 1024 / 1024,
    ),
  );

  async function upload(event) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;
    if (!file.size) {
      error.value = t("tooLarge", { limit: uploadLimit.value });
      return;
    }
    const extension = file.name.split(".").pop().toLowerCase();
    if (!UPLOAD_EXTENSIONS.includes(extension)) {
      error.value = t("uploadType");
      return;
    }

    // Reserve the tab while the file-picker change still carries user activation; opening it
    // only after the upload request finishes is blocked by browsers as an unsolicited popup.
    let reservedTab = reserveEditorTab();
    error.value = "";
    uploading.value = true;
    try {
      updateFileLimits(await api("/documents/formats"));
      if (!file.size || file.size > maxUploadBytes.value) {
        error.value = t("tooLarge", { limit: uploadLimit.value });
        return;
      }
      const body = new FormData();
      body.append("file", file);
      const document = await api("/documents/upload", { method: "POST", body });
      openDocument(document, { reservedTab });
      reservedTab = null;
      await refresh();
    } catch (e) {
      error.value = errorMessage(e);
    } finally {
      if (reservedTab && !reservedTab.closed) reservedTab.close();
      uploading.value = false;
    }
  }

  async function download(document, format = downloadFormat.value) {
    downloading.value = true;
    error.value = "";
    try {
      await api(
        `/documents/${document.id}/download?format=${format}&version=${document.version}`,
        { download: true },
      );
    } catch (e) {
      error.value = errorMessage(e);
    } finally {
      downloading.value = false;
    }
  }

  async function recoverDocument(document, purge = false) {
    if (purge && !window.confirm(t("purgeConfirm"))) return;
    error.value = "";
    try {
      await api(
        `/documents/${document.id}/${purge ? "purge?version=" + document.version : "recover"}`,
        purge
          ? { method: "DELETE" }
          : { method: "POST", body: { version: document.version } },
      );
      await refresh();
    } catch (e) {
      error.value = errorMessage(e);
    }
  }

  return {
    fileInput,
    uploading,
    downloading,
    downloadFormat,
    uploadLimit,
    upload,
    download,
    recoverDocument,
  };
}
