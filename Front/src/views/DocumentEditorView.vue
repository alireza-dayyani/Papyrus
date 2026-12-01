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
        ><span :class="{ 'save-error': ws.editorFailed }" role="status">{{
          ws.editorStatus
        }}</span>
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
    <iframe
      :ref="(el) => (ws.editorFrame.value = el)"
      :src="ws.editorSource"
      :sandbox="EDITOR_IFRAME_SANDBOX"
      :title="t('editor')"
      allow="clipboard-read; clipboard-write; fullscreen"
      class="editor-frame"
    ></iframe>
    <div v-if="ws.editorFailed" class="editor-warning" role="alert">
      {{ ws.editorStatus }} {{ t("recovery") }}
    </div>
  </div>
</template>