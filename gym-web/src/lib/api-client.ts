import axios, { type AxiosError, type InternalAxiosRequestConfig } from "axios";
import { toast } from "sonner";
import { DEMO_READ_ONLY_CODE } from "@/lib/demo";
import { toApiError, type ApiError } from "@/lib/api-error";
import {
  isStaleFor,
  markIdentityConfirmed,
  readSessionRecord,
  reportSessionSwitch,
  SessionSwitchedError,
} from "@/lib/auth-sync";
import { areaOf } from "@/lib/roles";
import { clearSessionHint, setSessionHint } from "@/lib/session-hint";
import { sessionEnded, sessionStarted } from "@/store/authSlice";
import type { AppStore } from "@/store/store";
import type { AuthResponse } from "@/types";

/**
 * The one Axios instance the app uses.
 * - baseURL is empty: calls go to /api/... on the same origin, and next.config.ts forwards them to the API.
 * - withCredentials: sends the httpOnly refresh-token cookie to /api/auth/*.
 */
export const apiClient = axios.create({
  baseURL: "",
  withCredentials: true,
  headers: { Accept: "application/json" },
});

// The store is created inside React (StoreProvider), so it is handed to us here
// instead of being imported. This avoids a circular import and a shared server-side store.
let appStore: AppStore | null = null;

export function injectStore(store: AppStore) {
  appStore = store;
}

/** The store handed to injectStore (null before the providers have rendered). */
export function getInjectedStore(): AppStore | null {
  return appStore;
}

/**
 * The language of the page ("en" or "ar"), from <html lang> (the [locale] layout sets it).
 * Sent as X-UI-Language on every call: the API uses it e.g. for the language of the invite email of
 * an account the admin creates (it follows the admin's page language).
 */
function uiLanguage(): string | null {
  if (typeof document === "undefined") return null;
  const lang = document.documentElement.lang;
  return lang.startsWith("ar") ? "ar" : lang.startsWith("en") ? "en" : null;
}

/**
 * Calls that sign someone in (or need nobody signed in). They may run while this tab still holds an
 * older identity, so the stale-identity check below must not block them.
 */
const SESSION_SWITCH_URLS = [
  "/api/auth/login",
  "/api/auth/register",
  "/api/auth/forgot-password",
  "/api/auth/reset-password",
  "/api/auth/accept-invite",
];

// Adds "Authorization: Bearer <token>" when the user is logged in, and the page language.
apiClient.interceptors.request.use((config) => {
  const auth = appStore?.getState().auth;

  // Another tab signed in as someone else (or signed out) since this tab last confirmed who it is:
  // never send a request as the previous user (it could still succeed: the access token lives 15 min).
  // This also covers a tab that was asleep and missed the broadcast.
  if (auth?.user && !SESSION_SWITCH_URLS.includes(config.url ?? "")) {
    const record = readSessionRecord();
    if (record && isStaleFor(record, auth.user.id)) {
      reportSessionSwitch(record);
      throw new SessionSwitchedError();
    }
  }

  if (auth?.accessToken) {
    config.headers.Authorization = `Bearer ${auth.accessToken}`;
  }
  const language = uiLanguage();
  if (language) config.headers["X-UI-Language"] = language;
  return config;
});

// ---------------------------------------------------------------------------------------------
// Silent refresh
// ---------------------------------------------------------------------------------------------

/**
 * A separate client for the refresh call, without our interceptors.
 * Otherwise a failing refresh would trigger another refresh, forever.
 */
const refreshClient = axios.create({ baseURL: "", withCredentials: true });

/** The refresh that is running right now, shared by everyone who asks for one. */
let refreshInFlight: Promise<AuthResponse | null> | null = null;

/**
 * Goes up by one every time someone signs in, signs up or signs out in this tab.
 * A refresh remembers the number it started with; if it changed by the time the answer arrives,
 * that answer belongs to the PREVIOUS session and is thrown away. Without this, a refresh sent with
 * the old (e.g. admin) cookie could finish after a new member logged in and put the admin back in the store.
 */
let sessionGeneration = 0;

/** Name of the Web Lock shared by refresh, login, register and logout (in every tab of this site). */
const AUTH_LOCK = "pf-auth-refresh";

/**
 * Runs `task` while holding the auth lock, so it never overlaps a refresh (or a login) in this tab
 * or another one. Overlapping matters because every response sets the refresh cookie: if an old
 * refresh answered after a new login, the browser would keep the OLD user's cookie.
 */
async function withAuthLock<T>(task: () => Promise<T>): Promise<T> {
  if (typeof navigator !== "undefined" && navigator.locks) {
    return await navigator.locks.request(AUTH_LOCK, task);
  }
  return task();
}

/**
 * Forgets the current session generation at once: every refresh (or response) already on its way is
 * ignored when it answers. Used when another tab changed the session (see features/auth/session.ts).
 */
export function invalidateSession() {
  sessionGeneration += 1;
}

/**
 * A refresh that is NOT the one already running: waits for that one (it may belong to an identity
 * that was just dropped, and would answer null), then asks again with the current cookie.
 */
export async function refreshSessionAgain(): Promise<AuthResponse | null> {
  await refreshInFlight?.catch(() => null);
  return refreshSession();
}

/**
 * Starts a session change (login, register, logout) and runs `task` safely:
 * - every refresh that started before is ignored when it answers (generation counter);
 * - the refresh still running in this tab is awaited first, so its cookie can't land after ours;
 * - the lock keeps refreshes from other tabs (and new ones in this tab) out until `task` is done.
 */
export async function changeSession<T>(task: () => Promise<T>): Promise<T> {
  sessionGeneration += 1;
  await refreshInFlight?.catch(() => null);
  return withAuthLock(async () => {
    // Bump again inside the lock: a refresh that slipped in while we waited is stale too.
    sessionGeneration += 1;
    return task();
  });
}

/**
 * Gets a new access token using the refresh cookie, and saves the new session in the store.
 * Returns the new session, or null if the user must log in again.
 *
 * The API gives every refresh token ONE use. If the same token is sent twice, it thinks the token
 * was stolen and signs the user out everywhere. So we make sure only one refresh runs at a time:
 * - in this tab: everyone who calls while a refresh is running gets the same promise;
 * - across tabs: the Web Locks API makes other tabs wait, so they send the NEW cookie, not the used one.
 */
export function refreshSession(): Promise<AuthResponse | null> {
  refreshInFlight ??= runRefresh().finally(() => {
    refreshInFlight = null;
  });
  return refreshInFlight;
}

async function runRefresh(): Promise<AuthResponse | null> {
  return withAuthLock(callRefreshEndpoint);
}

async function callRefreshEndpoint(): Promise<AuthResponse | null> {
  // Taken inside the lock: a refresh queued behind a login runs with the NEW cookie, so it is valid.
  const generation = sessionGeneration;
  // The user this tab is signed in as (none on a fresh page load). The API refuses (409) to refresh
  // when the cookie now belongs to someone else, instead of quietly turning this tab into that user.
  const heldUser = appStore?.getState().auth.user ?? null;
  const headers: Record<string, string> = {};
  if (heldUser) headers["X-Session-User"] = String(heldUser.id);
  const language = uiLanguage();
  if (language) headers["X-UI-Language"] = language;
  try {
    const response = await refreshClient.post<AuthResponse>("/api/auth/refresh", undefined, {
      headers,
    });
    // Someone signed in or out meanwhile: this answer is about the previous session.
    if (generation !== sessionGeneration) return null;
    // The API just told us whose cookie this is: changes recorded before now are already reflected.
    markIdentityConfirmed();
    // Update the hint first, so proxy.ts already knows the right area if we navigate next.
    setSessionHint(areaOf(response.data.user.roles));
    appStore?.dispatch(sessionStarted(response.data));
    return response.data;
  } catch (error) {
    if (generation !== sessionGeneration) return null;
    const apiError = toApiError(error as AxiosError<never>);
    // Another account signed in in this browser (another tab): the cookie is theirs now and was left
    // untouched. Drop this tab's session and follow the browser's current one.
    if (apiError.status === 409 && apiError.code === "Auth.SessionChanged") {
      reportSessionSwitch("conflict");
      return null;
    }

    // 401 = the refresh cookie is missing, expired or revoked: the session is really over.
    // Other errors (server down, 429 rate limit) keep the hint, so a later reload can try again.
    if (apiError.status === 401) {
      clearSessionHint();
    }
    appStore?.dispatch(sessionEnded("expired"));
    return null;
  }
}

/** Auth endpoints that must never trigger a refresh-and-retry (their 401s mean "wrong password" etc.). */
const NO_RETRY_URLS = [
  "/api/auth/login",
  "/api/auth/register",
  "/api/auth/refresh",
  "/api/auth/logout",
  "/api/auth/forgot-password",
  "/api/auth/reset-password",
  "/api/auth/accept-invite",
];

type RetriableConfig = InternalAxiosRequestConfig & { _retried?: boolean };

/**
 * When a request fails with 401 because the access token expired (after 15 minutes),
 * refresh once and repeat the request. The user never notices.
 * Every other failure becomes an ApiError, so components get one consistent error shape.
 */
apiClient.interceptors.response.use(
  (response) => response,
  async (error: AxiosError) => {
    // Not sent at all: this tab's identity is stale and the switch handler is taking over.
    if (error instanceof SessionSwitchedError) return Promise.reject(error);
    const original = error.config as RetriableConfig | undefined;
    const hadToken = Boolean(appStore?.getState().auth.accessToken);

    if (
      error.response?.status === 401 &&
      original &&
      !original._retried &&
      hadToken &&
      !NO_RETRY_URLS.includes(original.url ?? "")
    ) {
      original._retried = true;
      const session = await refreshSession();
      if (session) {
        original.headers.Authorization = `Bearer ${session.accessToken}`;
        return apiClient(original);
      }
    }

    await readBlobError(error);
    const apiError = toApiError(error as AxiosError<never>);
    // The read-only demo: one clear message, whatever button was pressed (forms show it too).
    if (apiError.code === DEMO_READ_ONLY_CODE)
      toast.info(apiError.message, { id: DEMO_READ_ONLY_CODE });
    return Promise.reject<ApiError>(apiError);
  },
);

/**
 * File downloads ask for responseType "blob", so when they fail the ProblemDetails body is a Blob
 * instead of an object. Turn it back into JSON, so the user sees the API's message
 * (e.g. "The export is limited to 10,000 rows") instead of "Request failed (400)".
 */
async function readBlobError(error: AxiosError) {
  const response = error.response;
  if (!response || !(response.data instanceof Blob) || !response.data.type.includes("json")) return;
  try {
    response.data = JSON.parse(await response.data.text());
  } catch {
    // Not valid JSON: keep the generic message.
  }
}
