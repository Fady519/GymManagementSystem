"use client";

import { logout } from "@/features/auth/api";
import { stopStaffHub } from "@/features/notifications/hub";
import { routing } from "@/i18n/routing";
import {
  changeSession,
  getInjectedStore,
  invalidateSession,
  refreshSessionAgain,
} from "@/lib/api-client";
import {
  announceSession,
  isNewerThanIdentity,
  isStaleFor,
  markIdentityConfirmed,
  SessionSwitchedError,
  type SessionSwitch,
} from "@/lib/auth-sync";
import { getQueryClient } from "@/lib/query-client";
import { AREA_HOME, areaOf, areaOfPath, landingPath } from "@/lib/roles";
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
  // The live notifications connection belongs to the old user too (staff only; a no-op otherwise).
  stopStaffHub();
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
      // Every other tab of this browser follows (they share the refresh cookie, which is ours now).
      announceSession("signed-in", auth.user.id, areaOf(auth.user.roles));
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
    } catch (error) {
      // This tab was still showing a user that another tab had already replaced: the cookie is NOT
      // ours, so nothing may be revoked or announced. The switch handler reloads this tab instead.
      if (error instanceof SessionSwitchedError) return;
      // Otherwise (offline...) ignore: the local session is cleared below anyway.
    }
    clearSessionHint();
    // Drop the token first, so nothing can refetch with it while the cache is being emptied.
    stopStaffHub();
    store?.dispatch(sessionEnded(reason));
    store?.dispatch(sidebarClosed());
    announceSession("signed-out", null, null);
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


// ---------------------------------------------------------------------------------------------
// Following a session change made in ANOTHER tab
// ---------------------------------------------------------------------------------------------

/** A message to show once after the reload (read by AuthSync). */
export type SwitchNotice = "otherAccount";

const NOTICE_KEY = "pf-auth-notice";

/** Returns (and forgets) the notice left for this page by followSessionSwitch, if any. */
export function takeSwitchNotice(): SwitchNotice | null {
  try {
    const value = window.sessionStorage.getItem(NOTICE_KEY);
    window.sessionStorage.removeItem(NOTICE_KEY);
    return value === "otherAccount" ? value : null;
  } catch {
    return null;
  }
}

function leaveSwitchNotice(notice: SwitchNotice) {
  try {
    window.sessionStorage.setItem(NOTICE_KEY, notice);
  } catch {
    // Storage blocked: the reload still happens, just without the message.
  }
}

/** "/ar" for Arabic pages, "" for English ones (the default language has no prefix). */
function localePrefixOf(pathname: string): { prefix: string; path: string } {
  for (const locale of routing.locales) {
    if (locale === routing.defaultLocale) continue;
    if (pathname === `/${locale}` || pathname.startsWith(`/${locale}/`)) {
      return { prefix: `/${locale}`, path: pathname.slice(locale.length + 1) || "/" };
    }
  }
  return { prefix: "", path: pathname };
}

/** The signed-in areas (/dashboard, /trainer, /me) and /account. Everything else is public. */
function isSignedInPage(path: string): boolean {
  return areaOfPath(path) !== null || path === "/account" || path.startsWith("/account/");
}

/** True while this tab is being reloaded into another session (nothing else may happen meanwhile). */
let leaving = false;

/**
 * Another tab signed in as someone else or signed out (or the API refused a refresh with 409
 * Auth.SessionChanged). The rule: this tab must stop being the previous user AT ONCE.
 *
 * 1. If this tab holds the same user, nothing changes (change-password in another tab, etc.).
 * 2. Otherwise the in-memory session is dropped right away: the generation is bumped (every refresh
 *    or answer on its way is ignored), the token and user are removed, and the query cache is cancelled
 *    and emptied.
 * 3. Then, on a signed-in page, the tab is RELOADED into the browser's current session:
 *      - another user signed in -> their home (/me, /trainer, /dashboard) with a short notice;
 *      - signed out             -> /login with a notice;
 *      - 409 (who is unknown)   -> the same URL: the page-load refresh (without X-Session-User)
 *        restores the new user and proxy.ts / the app shell open the right area.
 *    On a public page (website, login...), the tab just updates quietly (e.g. the header button).
 */
export async function followSessionSwitch(change: SessionSwitch): Promise<void> {
  if (leaving || typeof window === "undefined") return;
  const store = getInjectedStore();
  const auth = store?.getState().auth;
  // Still restoring the session on page load: that refresh runs after the other tab's change (they
  // share a lock), so it already gets the browser's current session.
  if (!store || !auth || auth.status === "unknown") return;

  const record = change === "conflict" ? null : change;
  // Older than what this tab already knows (e.g. it signed in itself afterwards).
  if (record && !isNewerThanIdentity(record)) return;
  const someoneSignedIn = change === "conflict" || change.type === "signed-in";

  // Nobody signed in here: just pick up the new session, if there is one.
  if (!auth.user) {
    if (someoneSignedIn) {
      markIdentityConfirmed(); // don't try again on every focus if the refresh fails
      await refreshSessionAgain();
    }
    return;
  }

  // Same user (e.g. they changed their password in another tab): nothing to do.
  if (record && !isStaleFor(record, auth.user.id)) return;

  invalidateSession();
  stopStaffHub();
  store.dispatch(sessionEnded("switched"));
  store.dispatch(sidebarClosed());
  await forgetCachedData();

  const { prefix, path } = localePrefixOf(window.location.pathname);
  if (!isSignedInPage(path)) {
    // Website or auth page: stay here, quietly showing the browser's current session.
    if (someoneSignedIn) {
      markIdentityConfirmed();
      await refreshSessionAgain();
    }
    return;
  }

  leaving = true;
  if (change === "conflict") {
    leaveSwitchNotice("otherAccount");
    window.location.reload();
  } else if (change.type === "signed-in" && change.area) {
    leaveSwitchNotice("otherAccount");
    window.location.replace(`${prefix}${AREA_HOME[change.area]}`);
  } else if (change.type === "signed-in") {
    leaveSwitchNotice("otherAccount");
    window.location.reload();
  } else {
    window.location.replace(`${prefix}/login?elsewhere=1`);
  }
}
