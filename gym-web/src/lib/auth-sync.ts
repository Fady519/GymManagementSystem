import { isArea, type Area } from "@/lib/roles";

/**
 * Keeps the tabs of this browser in agreement about WHO is signed in.
 *
 * Why: every tab shares one refresh cookie (gym_refresh), but each tab keeps its own access token and
 * user in memory. When tab B signs in as someone else (an invite link, register, a plain login), tab A
 * would otherwise keep working as the previous user (its access token stays valid for 15 minutes) and
 * its next refresh would quietly use the NEW user's cookie.
 *
 * How:
 *   - every sign-in / sign-out in a tab is announced on a BroadcastChannel ("gym-auth") AND written to
 *     localStorage (the `storage` event is the fallback for browsers without BroadcastChannel, and the
 *     stored record lets a tab that was asleep or frozen catch up when it wakes up);
 *   - each tab remembers when it last CONFIRMED its own identity (sign-in here, or a successful refresh,
 *     which tells what the cookie really is). A record newer than that, about another user or a sign-out,
 *     means this tab's identity is stale.
 *
 * This file has no React code: the API client uses it too (see api-client.ts).
 */

export type SessionChangeType = "signed-in" | "signed-out";

export type SessionRecord = {
  type: SessionChangeType;
  /** The signed-in user's id (JWT `sub`), null after a sign-out. */
  userId: number | null;
  /** The signed-in user's area, so other tabs know where to go without asking the API. */
  area: Area | null;
  /** Unique per announcement: the same change arrives twice (channel + storage) and is handled once. */
  sessionId: string;
  /** Date.now() of the change. */
  at: number;
  /** The tab that made the change (a tab ignores its own announcements). */
  source: string;
};

const CHANNEL_NAME = "gym-auth";
const STORAGE_KEY = "pf-auth-session";

function randomId(): string {
  if (typeof crypto !== "undefined" && typeof crypto.randomUUID === "function") {
    return crypto.randomUUID();
  }
  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2)}`;
}

/** This tab's id (a new one on every page load). */
const TAB_ID = randomId();

let channel: BroadcastChannel | null = null;

function getChannel(): BroadcastChannel | null {
  if (typeof window === "undefined" || typeof BroadcastChannel === "undefined") return null;
  channel ??= new BroadcastChannel(CHANNEL_NAME);
  return channel;
}

function parseRecord(raw: unknown): SessionRecord | null {
  if (!raw || typeof raw !== "object") return null;
  const r = raw as Partial<SessionRecord>;
  if (r.type !== "signed-in" && r.type !== "signed-out") return null;
  if (typeof r.sessionId !== "string" || typeof r.at !== "number" || typeof r.source !== "string") {
    return null;
  }
  return {
    type: r.type,
    userId: typeof r.userId === "number" ? r.userId : null,
    area: isArea(r.area) ? r.area : null,
    sessionId: r.sessionId,
    at: r.at,
    source: r.source,
  };
}

/** The last change announced by ANY tab of this browser (null if none, or storage is blocked). */
export function readSessionRecord(): SessionRecord | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = window.localStorage.getItem(STORAGE_KEY);
    return raw ? parseRecord(JSON.parse(raw)) : null;
  } catch {
    return null;
  }
}

/**
 * When this tab last confirmed who it is (Date.now()). Changes recorded before that are already
 * reflected in this tab's session; only newer ones can make it stale.
 */
let identityConfirmedAt = 0;

/** Called after a successful refresh: the API just told us whose cookie this is. */
export function markIdentityConfirmed() {
  identityConfirmedAt = Date.now();
}

/** Tells every other tab that this tab signed in (as `userId`) or signed out. */
export function announceSession(type: SessionChangeType, userId: number | null, area: Area | null) {
  if (typeof window === "undefined") return;
  const record: SessionRecord = {
    type,
    userId: type === "signed-in" ? userId : null,
    area: type === "signed-in" ? area : null,
    sessionId: randomId(),
    at: Date.now(),
    source: TAB_ID,
  };
  identityConfirmedAt = Math.max(identityConfirmedAt, record.at);
  handled.add(record.sessionId);
  try {
    // Also fires the `storage` event in the other tabs (the fallback channel).
    window.localStorage.setItem(STORAGE_KEY, JSON.stringify(record));
  } catch {
    // Storage blocked (private mode settings): the BroadcastChannel still works.
  }
  try {
    getChannel()?.postMessage(record);
  } catch {
    // Channel closed: the storage event still works.
  }
}

/**
 * True when `record` says the browser's session now belongs to someone other than `userId`
 * (another user, or nobody), and it happened after this tab last confirmed its identity.
 */
export function isStaleFor(record: SessionRecord | null, userId: number | null): boolean {
  if (!record || userId === null || !isNewerThanIdentity(record)) return false;
  return record.type === "signed-out" || record.userId !== userId;
}

/** True when `record` comes from another tab and happened after this tab last confirmed who it is. */
export function isNewerThanIdentity(record: SessionRecord): boolean {
  return record.source !== TAB_ID && record.at > identityConfirmedAt;
}

/** Announcements already handled (each arrives twice: channel and storage). */
const handled = new Set<string>();

/** Marks a record as handled; returns false if it already was. */
export function claimRecord(record: SessionRecord): boolean {
  if (handled.has(record.sessionId)) return false;
  handled.add(record.sessionId);
  return true;
}

/**
 * Calls `listener` for every change announced by ANOTHER tab (from the channel or the storage event).
 * Returns the function that stops listening.
 */
export function subscribeToSessionChanges(listener: (record: SessionRecord) => void): () => void {
  if (typeof window === "undefined") return () => {};

  const deliver = (raw: unknown) => {
    const record = parseRecord(raw);
    if (record && record.source !== TAB_ID) listener(record);
  };

  const onMessage = (event: MessageEvent) => deliver(event.data);
  const onStorage = (event: StorageEvent) => {
    if (event.key !== STORAGE_KEY || !event.newValue) return;
    try {
      deliver(JSON.parse(event.newValue));
    } catch {
      // Not our format: ignore.
    }
  };

  const bc = getChannel();
  bc?.addEventListener("message", onMessage);
  window.addEventListener("storage", onStorage);
  return () => {
    bc?.removeEventListener("message", onMessage);
    window.removeEventListener("storage", onStorage);
  };
}

// ---------------------------------------------------------------------------------------------
// The "this tab is stale" handler
// ---------------------------------------------------------------------------------------------

/**
 * What happened, as far as this tab is concerned:
 * - a record from another tab (another user signed in, or someone signed out);
 * - "conflict": the API refused a refresh with 409 Auth.SessionChanged (the cookie belongs to
 *   another user now), without telling us who.
 */
export type SessionSwitch = SessionRecord | "conflict";

let switchHandler: ((change: SessionSwitch) => void) | null = null;

/** Registered once by the AuthSync component (it can reach the store, the cache and the router). */
export function setSessionSwitchHandler(handler: ((change: SessionSwitch) => void) | null) {
  switchHandler = handler;
}

/** Hands a switch to the registered handler; without one (very early), a reload is the safe answer. */
export function reportSessionSwitch(change: SessionSwitch) {
  if (switchHandler) {
    switchHandler(change);
  } else if (typeof window !== "undefined") {
    window.location.reload();
  }
}

/**
 * Thrown (instead of sending the request) when a tab notices its identity is stale while about to call
 * the API. The switch handler takes over; callers should simply stop.
 */
export class SessionSwitchedError extends Error {
  constructor() {
    super("Another account signed in in this browser.");
    this.name = "SessionSwitchedError";
  }
}
