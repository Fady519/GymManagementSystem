"use client";

import { useCallback } from "react";
import { useMutation } from "@tanstack/react-query";
import { signOut } from "@/features/auth/session";
import { announceSession } from "@/lib/auth-sync";
import { areaOf } from "@/lib/roles";
import { setSessionHint } from "@/lib/session-hint";
import { sessionStarted } from "@/store/authSlice";
import { useAppDispatch, useAppSelector } from "@/store/store";
import type { AuthResponse } from "@/types";

/** The current session: status, user and the user's area (admin / trainer / member). */
export function useAuth() {
  const status = useAppSelector((state) => state.auth.status);
  const user = useAppSelector((state) => state.auth.user);
  const endReason = useAppSelector((state) => state.auth.endReason);
  return { status, user, endReason, area: user ? areaOf(user.roles) : null };
}

/**
 * Saves a NEW token for the SAME user (change-password). Switching to another user
 * (login, register, invite) goes through signIn in features/auth/session.ts instead.
 */
export function useStartSession() {
  const dispatch = useAppDispatch();
  return useCallback(
    (auth: AuthResponse) => {
      setSessionHint(areaOf(auth.user.roles));
      dispatch(sessionStarted(auth));
      // Same user: other tabs see their own id and change nothing (their next refresh uses the new cookie).
      announceSession("signed-in", auth.user.id, areaOf(auth.user.roles));
    },
    [dispatch],
  );
}

/**
 * Logs out. Even if the API call fails (e.g. offline), we still forget the session in this browser,
 * and the whole query cache, so the next person on this computer can't see this user's data.
 * The app shell sees the "logout" reason and takes the user to /login.
 */
export function useLogout() {
  return useMutation({ mutationFn: () => signOut("logout") });
}
