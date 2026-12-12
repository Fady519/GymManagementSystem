"use client";

import { useEffect, useState } from "react";
import { flushSync } from "react-dom";

/**
 * True while the browser prepares or shows the print preview (beforeprint -> afterprint).
 * flushSync makes React re-render before the browser lays the page out for paper,
 * so print-only versions (e.g. a fixed-width chart) are the ones that get printed.
 */
export function usePrinting(): boolean {
  const [printing, setPrinting] = useState(false);

  useEffect(() => {
    const before = () => flushSync(() => setPrinting(true));
    const after = () => setPrinting(false);
    window.addEventListener("beforeprint", before);
    window.addEventListener("afterprint", after);
    return () => {
      window.removeEventListener("beforeprint", before);
      window.removeEventListener("afterprint", after);
    };
  }, []);

  return printing;
}
