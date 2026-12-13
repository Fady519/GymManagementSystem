"use client";

import { useEffect, useState } from "react";

type ProofState = { key: string; url: string | null; error: unknown };

/**
 * Loads a private payment screenshot and gives back a blob: URL the <img> can show.
 * The proof endpoints need the access token, so a plain <img src="/api/..."> can't be used:
 * the file is fetched with the api client (token + silent refresh) as a Blob instead.
 * The URL is freed when the id changes or the component goes away. `retry()` loads it again.
 */
export function useProofUrl(
  id: number | null,
  enabled: boolean,
  fetchProof: (id: number) => Promise<Blob>,
) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<ProofState | null>(null);
  const key = `${id}:${attempt}`;
  const active = enabled && id !== null;

  useEffect(() => {
    if (!active || id === null) return;
    let cancelled = false;
    let url: string | null = null;
    fetchProof(id)
      .then((blob) => {
        if (cancelled) return;
        url = URL.createObjectURL(blob);
        setState({ key, url, error: null });
      })
      .catch((error: unknown) => {
        if (!cancelled) setState({ key, url: null, error });
      });
    return () => {
      cancelled = true;
      if (url) URL.revokeObjectURL(url);
    };
  }, [active, id, key, fetchProof]);

  // Only the answer for the current id counts (an old one may still be in state for a moment).
  const current = active && state?.key === key ? state : null;
  return {
    url: current?.url ?? null,
    error: current?.error ?? null,
    loading: active && current === null,
    retry: () => setAttempt((n) => n + 1),
  };
}
