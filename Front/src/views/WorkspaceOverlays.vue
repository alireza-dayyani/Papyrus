<script setup>
import DocumentHistory from "../DocumentHistory.vue";
import LibrarySettings from "../LibrarySettings.vue";
import CollaborationPanel from "../CollaborationPanel.vue";
import ReviewInbox from "../ReviewInbox.vue";
import AutomationPanel from "../AutomationPanel.vue";
import ModalFrame from "../ModalFrame.vue";
import { t } from "../i18n";
import { useWorkspace } from "../composables/useWorkspace";

const ws = useWorkspace();
</script>

<template>
  <DocumentHistory
    v-if="ws.user && ws.historyDocument"
    :document="ws.historyDocument"
    @close="ws.historyDocument = null"
    @restored="
      ws.historyDocument = null;
      ws.refresh();
    "
  />
  <LibrarySettings v-if="ws.user && ws.librarySettings" @close="ws.librarySettings = false" />
  <CollaborationPanel
    v-if="ws.user && ws.shareDocument"
    :document="ws.shareDocument"
    @close="
      ws.shareDocument = null;
      ws.refresh();
    "
  />
  <ReviewInbox v-if="ws.user && ws.reviewInbox" @close="ws.reviewInbox = false" />
  <AutomationPanel
    v-if="ws.user && ws.automationPanel"
    @close="
      ws.automationPanel = false;
      ws.refresh();
    "
  />
  <ModalFrame
    v-if="ws.dialog"
    :busy="ws.dialogBusy"
    labelledby="dialog-title"
    @close="ws.dialog = null"
  >
    <form @submit.prevent="ws.submitDialog">
      <div class="eyebrow muted">{{ t("workspace") }}</div>
      <h2 id="dialog-title">
        {{
          t(
            ws.dialog.kind === "create"
              ? "createTitle"
              : ws.dialog.kind === "rename"
                ? "renameTitle"
                : "deleteTitle",
          )
        }}
      </h2>
      <p v-if="ws.dialog.kind === 'delete'">
        {{ t("deleteText", { title: ws.dialog.document.title }) }}
      </p>
      <template v-else
        ><label for="title">{{ t("title") }}</label
        ><input
          id="title"
          v-model="ws.title"
          dir="auto"
          :placeholder="t('untitled')"
          maxlength="160"
          required
          autofocus
      /></template>
      <template v-if="ws.dialog.kind === 'create'"
        ><label for="document-template">{{ t("studio.templateSelect") }}</label>
        <select id="document-template" v-model="ws.chosenTemplate">
          <option value="">{{ t("createBlank") }}</option>
          <option
            v-for="item in ws.documentTemplates"
            :key="item.metadata.id"
            :value="item.metadata.id"
          >
            {{ item.metadata.title }} · v{{ item.metadata.version }}
          </option>
        </select>
      </template>
      <p v-if="ws.dialogError" class="error" role="alert">{{ ws.dialogError }}</p>
      <div class="dialog-actions">
        <button
          type="button"
          class="secondary"
          :disabled="ws.dialogBusy"
          @click="ws.dialog = null"
        >
          {{ t("cancel") }}</button
        ><button
          :class="ws.dialog.kind === 'delete' ? 'danger' : 'primary'"
          :disabled="ws.dialogBusy || (ws.dialog.kind !== 'delete' && !ws.title.trim())"
        >
          {{
            t(
              ws.dialogBusy
                ? "wait"
                : ws.dialog.kind === "create"
                  ? "create"
                  : ws.dialog.kind === "rename"
                    ? "saveName"
                    : "deleteDocument",
            )
          }}
        </button>
      </div>
    </form>
  </ModalFrame>
</template>