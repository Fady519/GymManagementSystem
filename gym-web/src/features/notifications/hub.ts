import type { HubConnection, ILogger, IRetryPolicy, LogLevel } from "@microsoft/signalr";
import { getInjectedStore, refreshSession } from "@/lib/api-client";
import { apiDirectUrl } from "@/lib/api-direct";
import {
  isNotificationType,
  type LiveNotification,
  type RefreshSignal,
} from "@/features/notifications/types";

/**
 * The live connection to the staff notifications hub (SignalR, /hubs/notifications on the API host).
 *
 * - Only staff: the app shell starts it for Admin / SuperAdmin only (see NotificationsLive), and the API
 *   refuses everyone else anyway.
 * - Direct to the API host: Vercel's rewrites can't carry WebSockets, so this is the one place where
 *   the browser talks to the API origin itself (NEXT_PUBLIC_API_DIRECT_URL, allowed in the CSP).
 * - Transport: SignalR's normal negotiation (skipNegotiation is NOT set) tries WebSockets first and
 *   falls back to Server-Sent Events, then long polling, when a proxy or network blocks WebSockets.
 * - Auth: the in-memory access token (refreshed first when it is about to expire). The API reads it
 *   from ?access_token= on /hubs paths only. The token is never logged (see the logger below).
 * - One user: the connection belongs to the user it was started for. Signing out or switching accounts
 *   (session.ts) stops it, and the token factory refuses to hand out another user's token.
 * - Resilient: automatic reconnect with growing delays (never gives up while the page is open); if
 *   the first start fails it is retried the same way. The browser coming back online retries at once.
 *
 * The SignalR library is loaded on demand, so pages for members / visitors never download it.
 */

export type HubStatus = "idle" | "connecting" | "connected" | "reconnecting" | "disconnected";

export type HubHandlers = {
  onNotification: (notification: LiveNotification) => void;
  onRefresh: (signal: RefreshSignal) => void;
  /** Reconnected after a drop: events may have been missed, so refresh what is on screen. */
  onReconnected: () => void;
};

export const HUB_PATH = "/hubs/notifications";

/** Delays before each reconnect attempt; the last one repeats forever. */
const RETRY_DELAYS_MS = [0, 2_000, 5_000, 10_000, 30_000, 60_000];

function retryDelay(attempt: number): number {
  return RETRY_DELAYS_MS[Math.min(attempt, RETRY_DELAYS_MS.length - 1)];
}

// ---------------------------------------------------------------------------------------------
// Status (for the UI and the fallback polling)
// ---------------------------------------------------------------------------------------------

let status: HubStatus = "idle";
const statusListeners = new Set<() => void>();

function setStatus(next: HubStatus) {
  if (status === next) return;
  status = next;
  statusListeners.forEach((listener) => listener());
}

export function getHubStatus(): HubStatus {
  return status;
}

export function subscribeHubStatus(listener: () => void): () => void {
  statusListeners.add(listener);
  return () => statusListeners.delete(listener);
}

// ---------------------------------------------------------------------------------------------
// The connection
// ---------------------------------------------------------------------------------------------

type HubSession = {
  userId: number;
  handlers: HubHandlers;
  connection: HubConnection | null;
  stopped: boolean;
  /** Failed start attempts in a row (for the delay before the next one). */
  attempt: number;
  timer: ReturnType<typeof setTimeout> | null;
  /** The API refused the last token (401): get a new one before the next attempt. */
  forceRefresh: boolean;
  onOnline: () => void;
};

let current: HubSession | null = null;

/** Never print the token (it is in the URL of WebSocket / SSE / long-polling requests). */
function redact(message: string): string {
  return message.replace(/access_token=[^&\s'"]+/gi, "access_token=[redacted]");
}

function makeLogger(levels: typeof LogLevel): ILogger {
  // Development: warnings and errors. Production: nothing (failures are retried quietly).
  const min = process.env.NODE_ENV === "development" ? levels.Warning : levels.None;
  return {
    log(level, message) {
      if (level < min || level === levels.None) return;
      const write = level >= levels.Error ? console.error : console.warn;
      write(`[notifications] ${redact(message)}`);
    },
  };
}

/** Seconds left before the JWT expires (NaN when it can't be read). */
function secondsLeft(token: string): number {
  try {
    const part = token.split(".")[1] ?? "";
    const json = atob(part.replace(/-/g, "+").replace(/_/g, "/"));
    const exp = (JSON.parse(json) as { exp?: number }).exp;
    return typeof exp === "number" ? exp - Date.now() / 1000 : Number.NaN;
  } catch {
    return Number.NaN;
  }
}

class SessionChangedError extends Error {
  constructor() {
    super("The signed-in user changed.");
    this.name = "SessionChangedError";
  }
}

/** The current access token of THIS session's user, refreshed first if it is (nearly) expired. */
async function tokenFor(session: HubSession): Promise<string> {
  const auth = getInjectedStore()?.getState().auth;
  if (session.stopped || !auth?.user || auth.user.id !== session.userId) {
    throw new SessionChangedError();
  }
  const token = auth.accessToken;
  if (token && !session.forceRefresh && !(secondsLeft(token) < 30)) return token;

  session.forceRefresh = false;
  const fresh = await refreshSession();
  if (session.stopped || !fresh || fresh.user.id !== session.userId) throw new SessionChangedError();
  return fresh.accessToken;
}

function parseNotification(raw: unknown): LiveNotification | null {
  if (!raw || typeof raw !== "object") return null;
  const n = raw as Record<string, unknown>;
  if (typeof n.id !== "number" || !isNotificationType(n.type)) return null;
  const payload: Record<string, string | null> = {};
  if (n.payload && typeof n.payload === "object") {
    for (const [key, value] of Object.entries(n.payload as Record<string, unknown>)) {
      payload[key] = typeof value === "string" ? value : value == null ? null : String(value);
    }
  }
  return {
    id: n.id,
    type: n.type,
    payload,
    link: typeof n.link === "string" ? n.link : null,
    createdAt: typeof n.createdAt === "string" ? n.createdAt : new Date().toISOString(),
  };
}

function statusCodeOf(error: unknown): number | null {
  const code = (error as { statusCode?: unknown } | null)?.statusCode;
  return typeof code === "number" ? code : null;
}

function scheduleStart(session: HubSession, delay = retryDelay(session.attempt)) {
  if (session.stopped) return;
  if (session.timer) clearTimeout(session.timer);
  session.timer = setTimeout(() => {
    session.timer = null;
    void startConnection(session);
  }, delay);
}

async function startConnection(session: HubSession) {
  const connection = session.connection;
  if (session.stopped || !connection) return;
  if (String(connection.state) !== "Disconnected") return;
  setStatus("connecting");
  try {
    await connection.start();
    if (session.stopped) {
      void connection.stop().catch(() => {});
      return;
    }
    session.attempt = 0;
    setStatus("connected");
  } catch (error) {
    if (session.stopped || error instanceof SessionChangedError) return;
    const code = statusCodeOf(error);
    // 403: this account may not use the hub (not staff). Don't keep knocking.
    if (code === 403) {
      setStatus("disconnected");
      return;
    }
    if (code === 401) session.forceRefresh = true;
    session.attempt += 1;
    setStatus("disconnected");
    scheduleStart(session);
  }
}

async function connect(session: HubSession, url: string) {
  setStatus("connecting");
  const signalR = await import("@microsoft/signalr");
  if (session.stopped) return;

  const retryPolicy: IRetryPolicy = {
    nextRetryDelayInMilliseconds: (context) =>
      session.stopped ? null : retryDelay(context.previousRetryCount),
  };

  const connection = new signalR.HubConnectionBuilder()
    // No `transport` and no `skipNegotiation`: negotiation picks WebSockets, then SSE, then long polling.
    .withUrl(url, { accessTokenFactory: () => tokenFor(session) })
    .withAutomaticReconnect(retryPolicy)
    .configureLogging(makeLogger(signalR.LogLevel))
    .build();

  connection.on("notification", (raw: unknown) => {
    const notification = parseNotification(raw);
    if (notification && !session.stopped) session.handlers.onNotification(notification);
  });
  connection.on("refresh", (raw: unknown) => {
    const topic = (raw as { topic?: unknown } | null)?.topic;
    if (typeof topic === "string" && !session.stopped) session.handlers.onRefresh({ topic });
  });
  connection.onreconnecting(() => {
    if (!session.stopped) setStatus("reconnecting");
  });
  connection.onreconnected(() => {
    if (session.stopped) return;
    setStatus("connected");
    session.handlers.onReconnected();
  });
  connection.onclose(() => {
    // Closed for good (stopped, or automatic reconnect could not continue): start again later.
    if (session.stopped) return;
    setStatus("disconnected");
    session.attempt += 1;
    scheduleStart(session);
  });

  session.connection = connection;
  await startConnection(session);
}

/**
 * Starts the live connection for staff user `userId` (stopping any other one first) and returns the
 * function that stops it. Calling it again for the same user just swaps the handlers.
 */
export function startStaffHub(userId: number, handlers: HubHandlers): () => void {
  if (typeof window === "undefined") return () => {};
  if (current && current.userId === userId && !current.stopped) {
    current.handlers = handlers;
    const same = current;
    return () => {
      if (current === same) stopStaffHub();
    };
  }
  stopStaffHub();

  const base = apiDirectUrl();
  if (!base) return () => {};

  const session: HubSession = {
    userId,
    handlers,
    connection: null,
    stopped: false,
    attempt: 0,
    timer: null,
    forceRefresh: false,
    onOnline: () => {
      if (String(session.connection?.state) === "Disconnected") scheduleStart(session, 0);
    },
  };
  current = session;
  window.addEventListener("online", session.onOnline);
  void connect(session, `${base}${HUB_PATH}`).catch(() => {
    // The library could not be loaded (offline): try again later.
    if (!session.stopped) {
      setStatus("disconnected");
      session.attempt += 1;
      if (session.timer) clearTimeout(session.timer);
      session.timer = setTimeout(() => {
        if (!session.stopped && !session.connection) void connect(session, `${base}${HUB_PATH}`);
      }, retryDelay(session.attempt));
    }
  });

  return () => {
    if (current === session) stopStaffHub();
  };
}

/**
 * Stops the live connection, whoever it belonged to. Called on sign-out and before switching to
 * another account (session.ts), and when the staff app shell goes away.
 */
export function stopStaffHub() {
  const session = current;
  current = null;
  setStatus("idle");
  if (!session) return;
  session.stopped = true;
  if (session.timer) clearTimeout(session.timer);
  session.timer = null;
  if (typeof window !== "undefined") window.removeEventListener("online", session.onOnline);
  const connection = session.connection;
  session.connection = null;
  if (connection) void connection.stop().catch(() => {});
}
