"use client";

import { useEffect } from "react";
import { useTranslations } from "next-intl";
import { toast } from "sonner";
import { followSessionSwitch, takeSwitchNotice } from "@/features/auth/session";
import { getInjectedStore } from "@/lib/api-client";
import {
  claimRecord,
  isNewerThanIdentity,
  isStaleFor,
  readSessionRecord,
  setSessionSwitchHandler,
  subscribeToSessionChanges,
} from "@/lib/auth-sync";
import { useAppSelector } from "@/store/store";

/**
 * Keeps this tab in step with sign-ins and sign-outs made in the other tabs of the browser
 * (see lib/auth-sync.ts and followSessionSwitch in features/auth/session.ts):
 * - listens to the "gym-auth" BroadcastChannel and the localStorage fallback;
 * - handles 409 Auth.SessionChanged from a refresh and the stale-identity check of the API client;
 * - when the tab wakes up (visible again, focused, restored from the back/forward cache, resumed
 *   after being frozen), compares the browser's last recorded change with its own session, in case
 *   it missed the message;
 * - after such a reload, shows "You were signed out because another account signed in".
 */
export function AuthSync() {
  // AuthNav: one of the namespaces every page receives (Auth is only sent to the auth pages).
  const t = useTranslations("AuthNav");

  useEffect(() => {
    setSessionSwitchHandler((change) => void followSessionSwitch(change));

    const stop = subscribeToSessionChanges((record) => {
      if (claimRecord(record)) void followSessionSwitch(record);
    });

    const recheck = () => {
      if (document.visibilityState !== "visible") return;
      const record = readSessionRecord();
      if (!record || !isNewerThanIdentity(record)) return;
      const user = getInjectedStore()?.getState().auth.user ?? null;
      // Held user replaced or signed out, or (signed out here) someone signed in meanwhile.
      if (user ? isStaleFor(record, user.id) : record.type === "signed-in") {
        void followSessionSwitch(record);
      }
    };

    document.addEventListener("visibilitychange", recheck);
    document.addEventListener("resume", recheck);
    window.addEventListener("focus", recheck);
    window.addEventListener("pageshow", recheck);
    return () => {
      stop();
      setSessionSwitchHandler(null);
      document.removeEventListener("visibilitychange", recheck);
      document.removeEventListener("resume", recheck);
      window.removeEventListener("focus", recheck);
      window.removeEventListener("pageshow", recheck);
    };
  }, []);

  // The message left by followSessionSwitch before it reloaded this tab. Shown once the session is
  // restored (by then the whole page, Toaster included, has hydrated; earlier toasts can be lost).
  const status = useAppSelector((state) => state.auth.status);
  useEffect(() => {
    if (status === "unknown") return;
    const notice = takeSwitchNotice();
    if (!notice) return;
    // No cleanup on purpose: the notice was already taken, so a second run can't show it again.
    window.setTimeout(() => {
      toast.info(t("sessionSwitched"), { id: "auth-switch", duration: 10_000 });
    }, 100);
  }, [status, t]);

  return null;
}
