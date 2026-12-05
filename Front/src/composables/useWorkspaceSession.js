import { ref } from "vue";
import { api, resetCsrf } from "../services/api.js";
import { errorMessage, t } from "../i18n";

/** Cookie session lifecycle: sign-in, sign-out, and bootstrap `/account/me`. */
export function useWorkspaceSession({ error }) {
  const user = ref(null);
  const loading = ref(true);
  const busy = ref(false);
  const mode = ref("login");
  const email = ref("");
  const password = ref("");
  const resetToken = ref("");
  const authNotice = ref("");

  async function loadAccount() {
    user.value = await api("/account/me");
    return user.value;
  }

  async function initialize(onReady) {
    try {
      await loadAccount();
      await onReady?.();
    } catch (e) {
      if (e.status !== 401) error.value = errorMessage(e, mode.value);
    } finally {
      loading.value = false;
    }
  }

  async function authenticate(onSignedIn) {
    busy.value = true;
    error.value = "";
    authNotice.value = "";
    try {
      if (mode.value === "forgot") {
        await api("/account/forgot-password", {
          method: "POST",
          body: { email: email.value },
        });
        authNotice.value = t("forgotSent");
        mode.value = "login";
        return;
      }
      if (mode.value === "reset") {
        await api("/account/reset-password", {
          method: "POST",
          body: {
            email: email.value,
            token: resetToken.value,
            password: password.value,
          },
        });
        authNotice.value = t("resetDone");
        mode.value = "login";
        password.value = "";
        resetToken.value = "";
        history.replaceState(null, "", "/");
        return;
      }
      user.value = await api("/account/" + mode.value, {
        method: "POST",
        body: { email: email.value, password: password.value },
      });
      if (user.value.requiresEmailConfirmation) {
        authNotice.value = t("confirmSent");
        user.value = null;
        mode.value = "login";
        return;
      }
      password.value = "";
      resetCsrf();
      await onSignedIn?.();
    } catch (e) {
      error.value = errorMessage(e, mode.value);
    } finally {
      busy.value = false;
    }
  }

  async function confirmEmail(userId, token) {
    busy.value = true;
    error.value = "";
    authNotice.value = "";
    try {
      const result = await api(
        `/account/confirm-email?userId=${encodeURIComponent(userId)}&token=${encodeURIComponent(token)}`,
      );
      authNotice.value = result.message || t("confirmDone");
      mode.value = "login";
      history.replaceState(null, "", "/");
    } catch (e) {
      error.value = errorMessage(e, mode.value);
    } finally {
      busy.value = false;
    }
  }

  function openReset(emailValue, token) {
    mode.value = "reset";
    email.value = emailValue;
    resetToken.value = token;
    error.value = "";
    authNotice.value = "";
  }

  async function signOutApi() {
    await api("/account/logout", { method: "POST" });
    user.value = null;
    resetCsrf();
  }

  async function logout(onAfterSignOut) {
    busy.value = true;
    try {
      await signOutApi();
      await onAfterSignOut?.();
    } catch (e) {
      error.value = errorMessage(e, mode.value);
    } finally {
      busy.value = false;
    }
  }

  async function syncSession() {
    const account = await loadAccount();
    return account;
  }

  return {
    user,
    loading,
    busy,
    mode,
    email,
    password,
    resetToken,
    authNotice,
    initialize,
    authenticate,
    confirmEmail,
    openReset,
    logout,
    syncSession,
  };
}