<script setup>
import LanguagePicker from "../LanguagePicker.vue";
import { t } from "../i18n";
import { EDITOR_IFRAME_SANDBOX } from "../editorEmbed.js";
import { useWorkspace } from "../composables/useWorkspace";

const ws = useWorkspace();
</script>

<template>
  <div class="editor-layout">
    <header class="editor-header">
      <button class="back-button" type="button" @click="ws.closeEditor">
        <span class="back-arrow">←</span> <span>{{ t("myDocuments") }}</span>
      </button>
      <div class="editor-title">
        <strong dir="auto">{{ ws.active.title }}</strong
        ><span
          :class="{ 'save-error': ws.editorFailed }"
          role="status"
          aria-live="polite"
          >{{ ws.editorStatus }}</span
        >
      </div>
      <div class="editor-tools">
        <LanguagePicker /><select
          v-model="ws.downloadFormat"
          :aria-label="t('format')"
          dir="ltr"
        >
          <option
            v-for="format in ['docx', 'pdf', 'txt', 'md', 'json']"
            :key="format"
            :value="format"
          >
            {{ format.toUpperCase() }}
          </option>
        </select>
        <button
          type="button"
          class="secondary"
          :disabled="
            ws.downloading || ws.editorDirty || ws.editorPending || ws.editorFailed
          "
          :title="ws.editorDirty ? t('saveFirst') : t('download')"
          @click="ws.download(ws.active)"
        >
          {{ t(ws.downloading ? "downloading" : "download") }}
        </button>
        <button
          type="button"
          class="primary"
          :disabled="ws.editorPending"
          @click="ws.requestSave"
        >
          {{ t(ws.editorPending ? "saving" : "save") }}
        </button>
      </div>
    </header>
    <p v-if="ws.error" class="error" role="alert">{{ ws.error }}</p>
    <div
      v-if="ws.editorConflict"
      class="editor-warning editor-conflict"
      role="alert"
    >
      <p>{{ t("conflictReload") }}</p>
      <button type="button" class="primary" @click="ws.reloadEditorFromServer">
        {{ t("reloadLatest") }}
      </button>
    </div>
    <iframe
      :key="ws.editorReloadKey"
      :ref="(el) => (ws.editorFrame = el)"
      :src="ws.editorSource"
      :sandbox="EDITOR_IFRAME_SANDBOX"
      :title="t('editor')"
      allow="clipboard-read; clipboard-write; fullscreen"
      class="editor-frame"
    />
    <div v-if="ws.editorFailed && !ws.editorConflict" class="editor-warning" role="alert">
      {{ ws.editorStatus }} {{ t("recovery") }}
    </div>
  </div>
</template>