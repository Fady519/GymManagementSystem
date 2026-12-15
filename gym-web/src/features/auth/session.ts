"use client";

import { logout } from "@/features/auth/api";
import { changeSession, getInjectedStore } from "@/lib/api-client";
import { getQueryClient } from "@/lib/query-client";
import { AREA_HOME, areaOf, landingPath } from "@/lib/roles";
import { clearSessionHint, setSessionHint } from "@/lib/session-hint";
import { sessionEnded, sessionStarted, type SessionEndReason } from "@/store/authSlice";
import { sidebarClosed } from "@/store/uiSlice";
import type { AuthResponse, CurrentUserResponse } from "@/types";

/**
 * Switching from one user to another in the same tab (log out, log in, sign up, accept an invite).
 *
 * The rule: nothing from the previous user may survive the switch. So every switch
 *   1. goes through changeSession (no refresh with the old cookie can answer afterwards and win);
 *   2. cancels running queries and empties the whole TanStack Query cache;
 *   3. resets the per-user Redux state (auth, and the UI bits like the mobile menu);
 *   4. only then stores the new session.
 */

/** Forgets every cached response and stops the ones still loading (they belong to the old user). */
async function forgetCachedData() {
  const queryClient = getQueryClient();
  await queryClient.cancelQueries();
  queryClient.clear();
}

/**
 * Signs in with `request` (login, register, or login after setting a password) and stores the NEW
 * session. Returns the AuthResponse, so the caller can redirect using the roles in it.
 */
export async function signIn(request: () => Promise<AuthResponse>): Promise<AuthResponse> {
  const store = getInjectedStore();
  try {
    return await changeSession(async () => {
      const auth = await request();
      await forgetCachedData();
      store?.dispatch(sidebarClosed());
      // The hint first, so proxy.ts already knows the right area when we navigate.
      setSessionHint(areaOf(auth.user.roles));
      store?.dispatch(sessionStarted(auth));
      return auth;
    });
  } catch (error) {
    // Wrong password etc. If the page-load refresh was thrown away because of this attempt,
    // the store may still say "unknown": settle it, so the page doesn't wait forever.
    if (store?.getState().auth.status === "unknown") store.dispatch(sessionEnded());
    throw error;
  }
}

/**
 * Ends the session in this browser: the API revokes the refresh token and deletes the cookie,
 * then the cache and the store are cleared. If the API call fails (offline), we still forget
 * everything locally.
 */
export async function signOut(reason?: SessionEndReason): Promise<void> {
  const store = getInjectedStore();
  await changeSession(async () => {
    try {
      await logout();
    } catch {
      // Ignore: the local session is cleared below anyway.
    }
    clearSessionHint();
    // Drop the token first, so nothing can refetch with it while the cache is being emptied.
    store?.dispatch(sessionEnded(reason));
    store?.dispatch(sidebarClosed());
    await forgetCachedData();
  });
}

/**
 * Where a user goes right after signing in, from THEIR roles (never from a previous user's state):
 * - a temporary password must be changed first: /account;
 * - `next` only if it is inside their own area (a member's /me/..., or /account);
 * - otherwise their home: /me, /trainer or /dashboard.
 */
export function homeAfterSignIn(user: CurrentUserResponse, next: string | null = null): string {
  const area = areaOf(user.roles);
  if (user.mustChangePassword) return "/account";
  return next ? landingPath(area, next) : AREA_HOME[area];
}
