import { EXECUTION_SHORTCUTS } from './executionKeys';

export const VERDICT_KINDS = ['PASSED', 'FAILED', 'BLOCKED', 'SKIPPED'] as const;

export type VerdictKind = (typeof VERDICT_KINDS)[number];

/**
 * The number keys, and the one place on this screen that is a second source of key truth.
 *
 * `executionKeys.ts` is the map both the handler and the overlay read, and the reason it exists is
 * that a shortcut written twice drifts. These four are not in it: they bind a **step** rather than
 * the case verdict its four letters bind, and the file is outside 007 T12's list. They are
 * therefore printed on the marks they operate — the render's own rule, *"printed on the buttons,
 * not hidden in a help page"* — rather than in the overlay, which would claim the map holds them.
 * Folding them into `EXECUTION_SHORTCUTS` needs that file, and is recorded in the plan as the
 * follow-up it is.
 */
export const STEP_VERDICT_KEYS = {
  '1': 'PASSED',
  '2': 'FAILED',
  '3': 'BLOCKED',
  '4': 'SKIPPED',
} as const satisfies Record<string, VerdictKind>;

/** The letter the overlay prints for a case verdict, read from the map rather than restated. */
export function verdictKey(kind: VerdictKind): string | undefined {
  return EXECUTION_SHORTCUTS.find(
    (shortcut) => shortcut.action.kind === 'verdict' && shortcut.action.verdict === kind,
  )?.display;
}
