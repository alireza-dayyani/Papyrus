<script setup>
import { onBeforeUnmount, provide, reactive, watch } from "vue";
import LetterEditor from "./LetterEditor.vue";
import { t } from "./i18n";
import { useWorkspaceApp } from "./composables/useWorkspaceApp";
import { WORKSPACE_KEY } from "./composables/useWorkspace";
import AuthView from "./views/AuthView.vue";
import DocumentEditorView from "./views/DocumentEditorView.vue";
import WorkspaceMainView from "./views/WorkspaceMainView.vue";
import WorkspaceOverlays from "./views/WorkspaceOverlays.vue";

const workspace = reactive(useWorkspaceApp());
provide(WORKSPACE_KEY, workspace);

function syncEditorChrome() {
  document.documentElement.classList.toggle(
    "editor-open",
    !!(workspace.active || workspace.activeLetter),
  );
}

watch(
  () => workspace.active || workspace.activeLetter,
  syncEditorChrome,
  { immediate: true },
);
onBeforeUnmount(() => document.documentElement.classList.remove("editor-open"));
</script>

<template>
  <div v-if="workspace.loading" class="loading">
    <img src="/icon.svg" alt="" width="48" />
    <p>{{ t("opening") }}</p>
  </div>
  <AuthView v-else-if="!workspace.user" />
  <LetterEditor
    v-else-if="workspace.activeLetter"
    :letter="workspace.activeLetter"
    @close="workspace.closeLetterEditor"
  />
  <DocumentEditorView v-else-if="workspace.active" />
  <WorkspaceMainView
    v-if="workspace.user && !workspace.active && !workspace.activeLetter"
  />
  <WorkspaceOverlays />
</template>