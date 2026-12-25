/**
 * `?from=` — the address the runner returns to (051 S5). It arrives in a link, so it is only
 * followed when it stays inside this app: a path from the root, with no second leading slash, no
 * backslash and no control character, each of which a browser can read as another host.
 */
export function returnAddress(from: string | null): string | null {
  if (!from?.startsWith('/') || from.startsWith('//')) return null;
  const unsafe = [...from].some((character) => character === '\\' || character < ' ');
  return unsafe ? null : from;
}

const SCREENS: readonly (readonly [RegExp, string])[] = [
  [/^\/$|\/today$/, 'Today'],
  [/\/board$/, 'Board'],
  [/\/ship-room\/proof$/, 'Proof map'],
  [/\/ship-room$/, 'Ship room'],
];

/** The name of the screen an accepted `from` points at, or null for one the runner cannot name. */
export function returnScreen(from: string): string | null {
  const path = from.split(/[?#]/)[0];
  return SCREENS.find(([pattern]) => pattern.test(path))?.[1] ?? null;
}

/** The query every link between the cases of a run carries: the layout and where to return. */
export function executionSearch(modeParam: string | null, from: string | null | undefined): string {
  const params = new URLSearchParams();
  if (modeParam) params.set('mode', modeParam);
  if (from) params.set('from', from);
  const query = params.toString();
  return query ? `?${query}` : '';
}
