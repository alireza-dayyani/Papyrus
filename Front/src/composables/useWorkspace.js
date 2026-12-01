import { inject } from "vue";

export const WORKSPACE_KEY = Symbol("papyrus-workspace");

export function useWorkspace() {
  const workspace = inject(WORKSPACE_KEY);
  if (!workspace) {
    throw new Error("Workspace context is missing.");
  }
  return workspace;
}