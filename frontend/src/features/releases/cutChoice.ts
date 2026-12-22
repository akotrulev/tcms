import type { CutInput, CutPreview } from '../../api/types';

/** What the Manager chose for one release of a cut. */
export interface ReleaseChoice {
  ticked: ReadonlySet<string>;
  /** Null until typed in: the proposal is shown, and the server is asked to take its own. */
  version: string | null;
  targetDate: string;
}

export const UNTOUCHED: ReleaseChoice = { ticked: new Set(), version: null, targetDate: '' };

/** What the cut sends for one release. A ticked key the preview no longer lists is dropped. */
export function cutChoiceOf(
  { contents }: CutPreview,
  { ticked, version, targetDate }: ReleaseChoice,
): Pick<CutInput, 'seenKeys' | 'holdBack' | 'nextVersion' | 'nextTargetDate'> {
  const seenKeys = contents.issues.map((issue) => issue.key);
  return {
    seenKeys,
    holdBack: seenKeys.filter((key) => ticked.has(key)),
    nextVersion: version?.trim() || null,
    nextTargetDate: targetDate || null,
  };
}
