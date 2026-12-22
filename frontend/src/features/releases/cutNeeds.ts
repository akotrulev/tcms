import type { CutPreview, IssueNeed, NeedLink, NeedPair, NeedStage } from '../../api/types';

/**
 * What the cut page warns about (plan 042 §2), computed from the previews of the releases chosen so
 * that ticks and added sections cost no request. The server applies the same rule inside the cut's
 * transaction, and its answer decides (D6).
 */

/** One release of the cut: what its preview showed, and the keys ticked **Hold back**. */
export interface CutSelection {
  preview: CutPreview;
  held: ReadonlySet<string>;
}

/** Where a needed issue stands, in order (plan 042 §2, plan 043 §2). */
const STAGE_ORDER: Record<NeedStage, number> = {
  NOT_IN_RELEASE: 0,
  OPEN: 1,
  CUT: 2,
  PRODUCTION: 3,
  CLOSED: 4,
};

export function isStageBelow(stage: NeedStage, target: NeedStage): boolean {
  return STAGE_ORDER[stage] < STAGE_ORDER[target];
}

/** Why a needed issue is not going, which decides what the page offers. */
export type UnmetWhy =
  | { kind: 'failed'; release: string }
  | { kind: 'other-release'; releaseId: string; release: string }
  | { kind: 'held-back' }
  | { kind: 'done' }
  | { kind: 'not-merged' }
  | { kind: 'no-stack' };

export interface UnmetNeed {
  need: IssueNeed;
  why: UnmetWhy;
}

export interface CutNeeds {
  unmet: UnmetNeed[];
  /** The needed side's notes: the issue needing one that goes waits in its own open release. */
  notes: IssueNeed[];
}

/** "Backend 2.5.0". The stack is null when it was cleared after the need was added. */
export function releaseName({ stack, version }: Pick<NeedLink, 'stack' | 'version'>): string {
  return [stack?.name, version].filter(Boolean).join(' ');
}

export function pairOf(need: IssueNeed): NeedPair {
  return { key: need.issue.key, needsKey: need.needs.key };
}

export function pairId({ key, needsKey }: NeedPair): string {
  return `${key}>${needsKey}`;
}

export function cutNeeds(releases: readonly CutSelection[]): CutNeeds {
  const listed = new Set<string>();
  const going = new Set<string>();
  const cutting = new Set(releases.map(({ preview }) => preview.contents.releaseId));
  const links = new Map<string, IssueNeed>();

  for (const { preview, held } of releases) {
    for (const story of preview.contents.issues) {
      for (const key of [story.key, ...story.tasks.map((task) => task.key)]) {
        listed.add(key);
        if (!held.has(story.key)) going.add(key);
      }
    }
    for (const need of preview.needs) links.set(pairId(pairOf(need)), need);
  }

  const unmet: UnmetNeed[] = [];
  const notes: IssueNeed[] = [];
  for (const need of links.values()) {
    const { issue, needs } = need;
    if (going.has(issue.key)) {
      /* One that failed testing is behind wherever its release has got to (plan 043). */
      if (needs.failed || (!going.has(needs.key) && isStageBelow(needs.stage, 'CUT'))) {
        unmet.push({ need, why: whyUnmet(needs, listed.has(needs.key)) });
      }
    } else if (
      going.has(needs.key) &&
      issue.stage === 'OPEN' &&
      issue.releaseId !== null &&
      !cutting.has(issue.releaseId)
    ) {
      notes.push(need);
    }
  }
  return { unmet, notes };
}

/** `listed` and not going is held back, as a story or with its story. */
function whyUnmet(needed: NeedLink, listed: boolean): UnmetWhy {
  if (needed.failed) return { kind: 'failed', release: releaseName(needed) };
  if (listed) return { kind: 'held-back' };
  if (needed.stage === 'OPEN' && needed.releaseId !== null) {
    return { kind: 'other-release', releaseId: needed.releaseId, release: releaseName(needed) };
  }
  if (needed.stack === null) return { kind: 'no-stack' };
  const merged = needed.status.kind === 'DONE' || needed.mergeWaiting !== null;
  return { kind: merged ? 'done' : 'not-merged' };
}
