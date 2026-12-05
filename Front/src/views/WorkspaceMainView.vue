<script setup>
import AdminPanel from "../AdminPanel.vue";
import StudioPanel from "../StudioPanel.vue";
import LanguagePicker from "../LanguagePicker.vue";
import AppIcon from "../AppIcon.vue";
import { language, t } from "../i18n";
import { useWorkspace } from "../composables/useWorkspace";

const ws = useWorkspace();
</script>

<template>
  <a class="skip-link" href="#workspace-main">{{ t("skipToContent") }}</a>
  <div class="workspace">
    <aside class="sidebar">
      <a class="brand" href="/" dir="ltr" @click.prevent="ws.showDocuments()"
        ><img src="/icon.svg" alt="" />Papyrus<span class="brand-dot">·</span></a
      >
      <div class="sidebar-heading">{{ t("workspace") }}</div>
      <nav class="workspace-nav" :aria-label="t('workspace')">
        <button
          type="button"
          class="nav-item"
          :class="{ active: !ws.trashView && !ws.studioView && !ws.adminView }"
          @click="ws.showDocuments()"
        >
          <AppIcon name="documents" />{{ t("myDocuments")
          }}<span class="count">{{
            new Intl.NumberFormat(language.tag).format(ws.documents.length)
          }}</span>
        </button>
        <button
          type="button"
          class="nav-item"
          :class="{ active: ws.studioView === 'templates' }"
          @click="ws.showStudio('templates')"
        >
          <AppIcon name="template" />{{ t("studio.templates") }}
        </button>
        <button
          type="button"
          class="nav-item"
          :class="{ active: ws.studioView && ws.studioView !== 'templates' }"
          @click="ws.showStudio('letters')"
        >
          <AppIcon name="mail" />{{ t("studio.letters") }}
        </button>
        <button type="button" class="nav-item" @click="ws.automationPanel = true">
          <AppIcon name="bolt" />{{ t("ws.automation") }}
        </button>
        <button type="button" class="nav-item" @click="ws.reviewInbox = true">
          <AppIcon name="review" />{{ t("ws.reviews") }}
        </button>
        <div class="nav-divider"></div>
        <button type="button" class="nav-item" @click="ws.librarySettings = true">
          <AppIcon name="storage" />{{ t("ws.storage") }}
        </button>
        <button
          type="button"
          class="nav-item"
          :class="{ active: ws.trashView && !ws.studioView && !ws.adminView }"
          @click="ws.showDocuments(true)"
        >
          <AppIcon name="trash" />{{ t("trash") }}
        </button>
        <button
          v-if="ws.user.isAdmin"
          type="button"
          class="nav-item"
          :class="{ active: ws.adminView }"
          @click="ws.showAdministration"
        >
          <AppIcon name="settings" />{{ t("administration") }}
        </button>
      </nav>
      <div class="account">
        <span class="avatar">{{ ws.greeting.slice(0, 1).toUpperCase() }}</span>
        <div>
          <strong dir="auto">{{ ws.greeting }}</strong
          ><span :title="ws.user.email" dir="ltr">{{ ws.user.email }}</span>
        </div>
        <button
          type="button"
          class="icon-button"
          :title="t('logout')"
          :aria-label="t('logout')"
          :disabled="ws.busy"
          @click="ws.logout"
        >
          ↪
        </button>
      </div>
    </aside>
    <main id="workspace-main" class="main-content" tabindex="-1">
      <header class="workspace-top">
        <span
          >{{ t("workspace") }} <span class="crumb">/</span>
          <strong>{{ ws.sectionTitle }}</strong></span
        >
        <div class="header-tools">
          <span class="private-badge">◇ {{ t("private") }}</span
          ><LanguagePicker />
        </div>
      </header>
      <AdminPanel
        v-if="ws.adminView && ws.user.isAdmin"
        embedded
        @close="ws.closeAdministration"
        @session-changed="ws.syncSession"
      />
      <StudioPanel
        v-if="ws.studioStarted"
        v-show="ws.studioView && !ws.adminView"
        :ref="(el) => (ws.studioPanel = el)"
        embedded
        :initial-tab="ws.studioTab"
        :initial-letter-id="ws.selectedLetterId"
        @tab-change="ws.studioNavigated"
        @close="ws.closeStudio"
        @open-document="ws.openStudioDocument"
        @open-letter-editor="ws.openLetterEditor"
      />
      <div v-show="!ws.studioView && !ws.adminView" class="content-body">
        <div class="workspace-greeting">
          <div>
            <div class="eyebrow muted">{{ ws.today }}</div>
            <h1>{{ t(ws.trashView ? "trash" : "myDocuments") }}</h1>
            <p>{{ t("greeting", { name: ws.greeting }) }}</p>
          </div>
          <div class="file-tools">
            <button
              type="button"
              class="secondary"
              :disabled="ws.uploading"
              @click="ws.fileInput.click()"
            >
              ↑ {{ t(ws.uploading ? "uploading" : "upload") }}</button
            ><button type="button" class="primary" @click="ws.showDialog('create')">
              ＋ {{ t("new") }}
            </button>
          </div>
        </div>
        <input
          :ref="(el) => (ws.fileInput = el)"
          class="visually-hidden"
          type="file"
          accept=".docx,.odt,.rtf,.txt,.md,.json"
          :aria-label="t('upload')"
          @change="ws.upload"
        />
        <p class="upload-help">{{ t("uploadHelp", { limit: ws.uploadLimit }) }}</p>
        <section class="documents-section" :aria-label="t('documents')">
          <div class="section-heading">
            <h2>
              {{ t(ws.trashView ? "trash" : "documents") }}
              <span>{{
                new Intl.NumberFormat(language.tag).format(ws.libraryTotal)
              }}</span>
            </h2>
            <label class="search"
              ><AppIcon name="search" /><input
                v-model="ws.search"
                type="search"
                maxlength="200"
                :placeholder="t('find')"
                :aria-label="t('find')"
            /></label>
          </div>
          <p v-if="ws.error" class="error" role="alert">{{ ws.error }}</p>
          <div v-if="!ws.visible.length" class="empty-state">
            <span class="empty-symbol" aria-hidden="true"
              ><AppIcon name="documents"
            /></span>
            <h3>
              {{ t(ws.search ? "noMatches" : ws.trashView ? "emptyTrash" : "empty") }}
            </h3>
            <p>
              {{
                t(ws.search ? "tryTitle" : ws.trashView ? "trashHelp" : "emptyText")
              }}
            </p>
            <button
              v-if="!ws.search && !ws.trashView"
              type="button"
              class="text-button"
              @click="ws.showDialog('create')"
            >
              {{ t("create") }} ↗
            </button>
          </div>
          <div v-else class="document-grid">
            <article
              v-for="document in ws.visible"
              :key="document.id"
              class="document-card"
            >
              <button
                type="button"
                class="document-preview"
                :aria-label="t('open', { title: document.title })"
                :disabled="ws.trashView"
                @click="ws.open(document)"
              >
                <div class="preview-paper" aria-hidden="true">
                  <b dir="auto">{{ document.title }}</b
                  ><span></span><span></span><span></span
                  ><span class="short-line"></span>
                </div>
                <span class="document-type">{{ t("document") }}</span>
              </button>
              <div class="document-info">
                <button
                  type="button"
                  class="document-name"
                  dir="auto"
                  :disabled="ws.trashView"
                  @click="ws.open(document)"
                >
                  {{ document.title }}
                </button>
                <div class="document-meta">
                  <span>{{ ws.date(document.updatedAt) }}</span
                  ><span>{{ ws.size(document.size) }}</span>
                </div>
                <div v-if="ws.trashView" class="document-actions">
                  <button type="button" @click="ws.recoverDocument(document)">
                    {{ t("restore") }}
                  </button>
                  <button
                    type="button"
                    class="delete-link"
                    @click="ws.recoverDocument(document, true)"
                  >
                    {{ t("purge") }}
                  </button>
                </div>
                <div v-else class="document-actions">
                  <button
                    v-if="
                      !document.permission || document.permission === 'owner'
                    "
                    type="button"
                    @click="ws.shareDocument = document"
                  >
                    {{ t("ws.sharing") }}
                  </button>
                  <button
                    v-if="
                      !document.permission || document.permission === 'owner'
                    "
                    type="button"
                    @click="ws.historyDocument = document"
                  >
                    {{ t("history") }}
                  </button>
                  <button
                    v-if="document.permission !== 'read'"
                    type="button"
                    @click="ws.showDialog('rename', document)"
                  >
                    {{ t("rename") }}</button
                  ><button
                    type="button"
                    :disabled="ws.downloading"
                    @click="ws.download(document, 'docx')"
                  >
                    {{ t("download") }} DOCX</button
                  ><button
                    v-if="
                      !document.permission || document.permission === 'owner'
                    "
                    type="button"
                    class="delete-link"
                    @click="ws.showDialog('delete', document)"
                  >
                    {{ t("delete") }}
                  </button>
                </div>
              </div>
            </article>
          </div>
          <button
            v-if="ws.libraryMore"
            type="button"
            :disabled="ws.loadingMore"
            @click="ws.loadMoreDocuments"
          >
            {{ t("loadMore") }}
          </button>
        </section>
        <footer class="workspace-footer">
          <span>{{ t("pace") }}</span
          ><span>{{ t("savedPrivate") }}</span>
        </footer>
      </div>
    </main>
  </div>
</template>