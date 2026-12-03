export type UserRole = "Owner" | "Admin" | "Employee";

export interface AuthenticatedUser {
  id: string;
  username: string;
  fullName: string;
  role: UserRole;
  branchId: string | null;
}

export interface LoginResponse {
  accessToken: string;
  tokenType: "Bearer";
  expiresAt: string;
  user: AuthenticatedUser;
}

const TOKEN_KEY = "razen.accessToken";
const USER_KEY = "razen.authenticatedUser";
export const SESSION_CHANGED_EVENT = "razen:session-changed";
export const AUTH_EXPIRED_EVENT = "razen:auth-expired";

export function saveSession(response: LoginResponse): void {
  localStorage.setItem(TOKEN_KEY, response.accessToken);
  localStorage.setItem(USER_KEY, JSON.stringify(response.user));
  window.dispatchEvent(new Event(SESSION_CHANGED_EVENT));
}

export function readSession(): { token: string; user: AuthenticatedUser } | null {
  const token = localStorage.getItem(TOKEN_KEY);
  const serializedUser = localStorage.getItem(USER_KEY);
  if (!token || !serializedUser) return null;

  try {
    return { token, user: JSON.parse(serializedUser) as AuthenticatedUser };
  } catch {
    clearSession();
    return null;
  }
}

export function clearSession(): void {
  localStorage.removeItem(TOKEN_KEY);
  localStorage.removeItem(USER_KEY);
  if (typeof window !== "undefined") window.dispatchEvent(new Event(SESSION_CHANGED_EVENT));
}
