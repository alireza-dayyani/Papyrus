<script setup>
import LanguagePicker from "../LanguagePicker.vue";
import { t } from "../i18n";
import { useWorkspace } from "../composables/useWorkspace";

const ws = useWorkspace();

const titles = {
  login: "welcome",
  register: "join",
  forgot: "forgotTitle",
  reset: "resetTitle",
};
const intros = {
  login: "loginIntro",
  register: "registerIntro",
  forgot: "forgotIntro",
  reset: "resetIntro",
};
const submitLabels = {
  login: "enter",
  register: "createAccount",
  forgot: "sendReset",
  reset: "saveNewPassword",
};
</script>

<template>
  <div class="auth-layout">
    <a class="skip-link" href="#auth-main">{{ t("skipToContent") }}</a>
    <aside class="auth-story">
      <a class="brand brand-light" href="/" dir="ltr"
        ><img src="/icon.svg" alt="" />Papyrus<span class="brand-dot">·</span></a
      >
      <div class="story-copy">
        <div class="eyebrow">{{ t("storyTag") }}</div>
        <h1>{{ t("storyTitle") }}</h1>
        <p>{{ t("storyText") }}</p>
      </div>
      <div class="story-bottom">
        <span class="story-rule"></span><span>{{ t("yourWords") }}</span
        ><span dir="ltr">01 — ∞</span>
      </div>
      <div class="paper-art" aria-hidden="true">
        <span>{{ t("page") }}</span>
        <div></div>
        <div></div>
        <div></div>
        <i>i.</i>
      </div>
    </aside>
    <main id="auth-main" class="auth-main" tabindex="-1">
      <div class="auth-top">
        <span>{{ t("place") }}</span
        ><LanguagePicker />
      </div>
      <form class="auth-form" @submit.prevent="ws.authenticate">
        <div class="eyebrow muted">{{ t("personal") }}</div>
        <h2>{{ t(titles[ws.mode] || "welcome") }}</h2>
        <p class="auth-intro">
          {{ t(intros[ws.mode] || "loginIntro") }}
        </p>
        <div
          v-if="ws.mode === 'login' || ws.mode === 'register'"
          class="auth-tabs"
          role="group"
          :aria-label="t('register')"
        >
          <button
            type="button"
            :class="{ selected: ws.mode === 'login' }"
            @click="
              ws.mode = 'login';
              ws.error = '';
            "
          >
            {{ t("login") }}
          </button>
          <button
            type="button"
            :class="{ selected: ws.mode === 'register' }"
            @click="
              ws.mode = 'register';
              ws.error = '';
            "
          >
            {{ t("register") }}
          </button>
        </div>
        <label for="email">{{ t("email") }}</label
        ><input
          id="email"
          v-model="ws.email"
          dir="ltr"
          type="email"
          placeholder="you@example.com"
          autocomplete="email"
          maxlength="254"
          required
        />
        <template v-if="ws.mode !== 'forgot'">
          <label for="password">{{ t("password") }}</label
          ><input
            id="password"
            v-model="ws.password"
            dir="ltr"
            type="password"
            :autocomplete="
              ws.mode === 'login'
                ? 'current-password'
                : ws.mode === 'reset'
                  ? 'new-password'
                  : 'new-password'
            "
            :minlength="ws.mode === 'login' ? 1 : 10"
            maxlength="128"
            :placeholder="t('passwordPlaceholder')"
            required
          />
          <p v-if="ws.mode === 'register'" class="field-help">
            {{ t("passwordHelp") }}
          </p>
        </template>
        <p v-if="ws.authNotice" class="field-help" role="status">{{ ws.authNotice }}</p>
        <p v-if="ws.error" class="error" role="alert">{{ ws.error }}</p>
        <button class="primary auth-submit" :disabled="ws.busy">
          {{
            t(ws.busy ? "wait" : submitLabels[ws.mode] || "enter")
          }}<span aria-hidden="true">↗</span>
        </button>
        <p v-if="ws.mode === 'login'" class="field-help">
          <button
            type="button"
            class="link-button"
            @click="
              ws.mode = 'forgot';
              ws.error = '';
              ws.authNotice = '';
            "
          >
            {{ t("forgotPassword") }}
          </button>
        </p>
        <p v-else-if="ws.mode === 'forgot' || ws.mode === 'reset'" class="field-help">
          <button
            type="button"
            class="link-button"
            @click="
              ws.mode = 'login';
              ws.error = '';
            "
          >
            {{ t("login") }}
          </button>
        </p>
        <p class="privacy-note">◇ {{ t("privacy") }}</p>
      </form>
      <footer class="auth-footer">
        <span>{{ t("footer") }}</span
        ><span dir="ltr">Papyrus · {{ new Date().getFullYear() }}</span>
      </footer>
    </main>
  </div>
</template>