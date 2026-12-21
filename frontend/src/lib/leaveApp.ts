/** Schemes that run or read something instead of going somewhere. */
const REFUSED = new Set(['javascript:', 'data:', 'vbscript:', 'blob:', 'file:']);

/**
 * Sends the browser back to an outside app. Native apps register their own schemes, so the list is of
 * what is refused. Answers false, and goes nowhere, for those or for an address that does not parse.
 */
export function leaveApp(url: string): boolean {
  let target: URL;
  try {
    target = new URL(url);
  } catch {
    return false;
  }
  if (REFUSED.has(target.protocol)) return false;
  go(target.href);
  return true;
}

/** jsdom cannot navigate, so a test replaces this one step and nothing of the check above. */
export let go = (href: string): void => window.location.assign(href);

export function replaceNavigationForTests(replacement: (href: string) => void): () => void {
  const real = go;
  go = replacement;
  return () => {
    go = real;
  };
}
