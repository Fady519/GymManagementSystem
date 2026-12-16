"use client";

import { useCallback, useSyncExternalStore } from "react";

/**
 * Per-user notification settings, kept in this browser (localStorage), e.g. for the front-desk PC.
 * - sound: a short chime for each live notification (default off);
 * - bookingToasts: pop-ups for bookings / cancellations, which are frequent and low priority
 *   (default off; they are always listed in the bell).
 */
export type NotificationPrefs = { sound: boolean; bookingToasts: boolean };

const DEFAULTS: NotificationPrefs = { sound: false, bookingToasts: false };

const keyFor = (userId: number) => `pf-notification-prefs:${userId}`;

/** The cached value per user, so useSyncExternalStore gets the same object until it changes. */
const cache = new Map<number, NotificationPrefs>();
const listeners = new Set<() => void>();

export function readNotificationPrefs(userId: number): NotificationPrefs {
  const cached = cache.get(userId);
  if (cached) return cached;
  let prefs = DEFAULTS;
  try {
    const raw = window.localStorage.getItem(keyFor(userId));
    if (raw) {
      const parsed = JSON.parse(raw) as Partial<NotificationPrefs>;
      prefs = {
        sound: parsed.sound === true,
        bookingToasts: parsed.bookingToasts === true,
      };
    }
  } catch {
    // Storage blocked or bad JSON: the defaults.
  }
  cache.set(userId, prefs);
  return prefs;
}

function writeNotificationPrefs(userId: number, prefs: NotificationPrefs) {
  cache.set(userId, prefs);
  try {
    window.localStorage.setItem(keyFor(userId), JSON.stringify(prefs));
  } catch {
    // Storage blocked: the setting lasts until the page is reloaded.
  }
  listeners.forEach((listener) => listener());
}

function subscribe(listener: () => void) {
  listeners.add(listener);
  // Another tab changed them.
  const onStorage = (event: StorageEvent) => {
    if (event.key?.startsWith("pf-notification-prefs:")) {
      cache.clear();
      listener();
    }
  };
  window.addEventListener("storage", onStorage);
  return () => {
    listeners.delete(listener);
    window.removeEventListener("storage", onStorage);
  };
}

export function useNotificationPrefs(userId: number) {
  const prefs = useSyncExternalStore(
    subscribe,
    () => readNotificationPrefs(userId),
    () => DEFAULTS,
  );
  const update = useCallback(
    (change: Partial<NotificationPrefs>) =>
      writeNotificationPrefs(userId, { ...readNotificationPrefs(userId), ...change }),
    [userId],
  );
  return [prefs, update] as const;
}
