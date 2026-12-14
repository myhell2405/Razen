export type UserRole = "Owner" | "Admin" | "Employee";

export interface AuthenticatedUser {
  id: string;
  username: string;
  fullName: string;
  role: UserRole;
  branchId: string | null;
  branchName: string | null;
  branchIds: string[];
  branchNames: string[];
}

export interface LoginResponse {
  accessToken: string;
  tokenType: "Bearer";
  expiresAt: string;
  user: AuthenticatedUser;
}

export interface UserSession {
  token: string;
  user: AuthenticatedUser;
  expiresAt: string;
}

const TOKEN_KEY = "razen.accessToken";
const USER_KEY = "razen.authenticatedUser";
const EXPIRES_KEY = "razen.sessionExpiresAt";
const ACTIVE_BRANCH_KEY = "razen.activeBranchId";
export const SESSION_CHANGED_EVENT = "razen:session-changed";
export const ACTIVE_BRANCH_CHANGED_EVENT = "razen:active-branch-changed";
export const AUTH_EXPIRED_EVENT = "razen:auth-expired";

function sessionStores(): Storage[] {
  return [window.sessionStorage, window.localStorage];
}

function getValidStoredSession(): UserSession | null {
  for (const storage of sessionStores()) {
    const token = storage.getItem(TOKEN_KEY);
    const serializedUser = storage.getItem(USER_KEY);
    const expiresAt = storage.getItem(EXPIRES_KEY);
    if (!token || !serializedUser || !expiresAt) continue;

    try {
      const user = JSON.parse(serializedUser) as AuthenticatedUser;
      const expiry = Date.parse(expiresAt);
      if (user.role === "Employee" && storage === window.localStorage) continue;
      if (!Number.isFinite(expiry) || expiry <= Date.now()) continue;
      return { token, user, expiresAt };
    } catch {
      continue;
    }
  }
  return null;
}

export function saveSession(response: LoginResponse): void {
  const storage = response.user.role === "Employee" ? window.sessionStorage : window.localStorage;
  const otherStorage = storage === window.sessionStorage ? window.localStorage : window.sessionStorage;
  for (const key of [TOKEN_KEY, USER_KEY, EXPIRES_KEY]) otherStorage.removeItem(key);
  storage.setItem(TOKEN_KEY, response.accessToken);
  storage.setItem(USER_KEY, JSON.stringify(response.user));
  storage.setItem(EXPIRES_KEY, response.expiresAt);
  window.dispatchEvent(new Event(SESSION_CHANGED_EVENT));
}

export function getSerializedUserSnapshot(): string | null {
  const session = getValidStoredSession();
  return session ? JSON.stringify(session.user) : null;
}

export function getAccessToken(): string | null {
  return getValidStoredSession()?.token ?? null;
}

export function readSession(): UserSession | null {
  const session = getValidStoredSession();
  if (!session) clearSession();
  return session;
}

export function clearSession(): void {
  if (typeof window === "undefined") return;
  for (const storage of sessionStores()) {
    storage.removeItem(TOKEN_KEY);
    storage.removeItem(USER_KEY);
    storage.removeItem(EXPIRES_KEY);
  }
  window.localStorage.removeItem(ACTIVE_BRANCH_KEY);
  window.dispatchEvent(new Event(SESSION_CHANGED_EVENT));
}

export function getActiveBranchId(user: AuthenticatedUser): string {
  const assignedBranchIds = user.branchIds?.length ? user.branchIds : user.branchId ? [user.branchId] : [];
  if (user.role !== "Admin" || typeof window === "undefined") return assignedBranchIds[0] ?? "";
  const storedBranchId = window.localStorage.getItem(ACTIVE_BRANCH_KEY);
  return storedBranchId && assignedBranchIds.includes(storedBranchId)
    ? storedBranchId
    : assignedBranchIds[0] ?? "";
}

export function setActiveBranchId(user: AuthenticatedUser, branchId: string): void {
  const assignedBranchIds = user.branchIds?.length ? user.branchIds : user.branchId ? [user.branchId] : [];
  if (user.role !== "Admin" || !assignedBranchIds.includes(branchId)) return;
  window.localStorage.setItem(ACTIVE_BRANCH_KEY, branchId);
  window.dispatchEvent(new Event(ACTIVE_BRANCH_CHANGED_EVENT));
}

export function getHomePath(role: UserRole): string {
  if (role === "Employee") return "/dashboard";
  if (role === "Admin") return "/dashboard";
  return "/dashboard";
}

export function getRoleLabel(role: UserRole): string {
  if (role === "Employee") return "Kasir";
  if (role === "Admin") return "Manajer";
  return "Owner";
}
