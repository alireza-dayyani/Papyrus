import { ref } from "vue";
import { api, resetCsrf } from "../services/api.js";
import { errorMessage } from "../i18n";

/** Cookie session lifecycle: sign-in, sign-out, and bootstrap `/account/me`. */
export function useWorkspaceSession({ error }) {
  const user = ref(null);
  const loading = ref(true);
  const busy = ref(false);
  const mode = ref("login");
  const email = ref("");
  const password = ref("");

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
    try {
      user.value = await api("/account/" + mode.value, {
        method: "POST",
        body: { email: email.value, password: password.value },
      });
      password.value = "";
      resetCsrf();
      await onSignedIn?.();
    } catch (e) {
      error.value = errorMessage(e, mode.value);
    } finally {
      busy.value = false;
    }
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
    initialize,
    authenticate,
    logout,
    syncSession,
  };
}