/**
 * Plan 043 D6: what the production and close dialogs show before anything is sent, over the contents of
 * the releases chosen. Pure, against the plan's §2 tables; the server applies the same rules inside the
 * step's transaction and its answer decides.
 */
import type {
  NeedLink,
  NeedPair,
  ReleaseContents,
  ReleaseIssue,
  ReleaseStepInput,
} from '../../api/types';
import { isStageBelow, pairId, releaseName } from './cutNeeds';
import { blockingKeys } from './testingSummary';

export type ReleaseStep = 'production' | 'close';

export type StepBlocker =
  | { kind: 'not-cut' | 'already-in-production' | 'not-in-production' }
  | { kind: 'smoke-missing' | 'smoke-failed' }
  | { kind: 'must-test'; keys: string[] };

/**
 * What stops the step for one release, in the order the server refuses. The production mark warns about
 * testing and never refuses it (AC13), so only a release it cannot apply to stops it.
 */
export function stepBlockers(step: ReleaseStep, contents: ReleaseContents): StepBlocker[] {
  if (contents.status !== 'CUT') return [{ kind: 'not-cut' }];
  if (step === 'production') {
    return contents.productionAt === null ? [] : [{ kind: 'already-in-production' }];
  }
  if (contents.productionAt === null) return [{ kind: 'not-in-production' }];

  const blockers: StepBlocker[] = [];
  if (contents.smokeTest === null) blockers.push({ kind: 'smoke-missing' });
  else if (contents.smokeTest.result === 'FAIL') blockers.push({ kind: 'smoke-failed' });
  const keys = blockingKeys(contents.issues);
  if (keys.length > 0) blockers.push({ kind: 'must-test', keys });
  return blockers;
}

const byNumber = (a: string, b: string) => a.localeCompare(b, 'en', { numeric: true });

/** Every issue that has not passed, in number order. */
export function unpassedIssues({ issues }: Pick<ReleaseContents, 'issues'>): ReleaseIssue[] {
  return issues
    .filter((issue) => issue.testState !== 'PASSED')
    .sort((a, b) => byNumber(a.key, b.key));
}

/** At the close a failed issue leaves for the next release; the rest ship unverified (AC17). */
export function movesAtClose({ testState }: Pick<ReleaseIssue, 'testState'>): boolean {
  return testState === 'FAILED' || testState === 'RETEST';
}

export interface StepNeed {
  pair: NeedPair;
  need: NeedLink;
}

/**
 * The needs a step would leave behind: the needed issue failed testing, or it is not in a release
 * taking the step and has not reached the step's stage. A story's tasks need things too.
 */
export function unmetAtStep(step: ReleaseStep, releases: readonly ReleaseContents[]): StepNeed[] {
  const target = step === 'production' ? 'PRODUCTION' : 'CLOSED';
  const holders = releases.flatMap((release) =>
    release.issues.flatMap((issue) => [issue, ...issue.tasks]),
  );
  const taking = new Set(holders.map((holder) => holder.key));
  const unmet = new Map<string, StepNeed>();

  for (const { key, needs } of holders) {
    for (const need of needs) {
      if (need.failed || (!taking.has(need.key) && isStageBelow(need.stage, target))) {
        const pair = { key, needsKey: need.key };
        unmet.set(pairId(pair), { pair, need });
      }
    }
  }
  return [...unmet.values()].sort(
    (a, b) => byNumber(a.pair.key, b.pair.key) || byNumber(a.pair.needsKey, b.pair.needsKey),
  );
}

export interface OtherRelease {
  releaseId: string;
  name: string;
}

/**
 * The releases that could take the same step and so meet a need: the needed issue's own, at the stage
 * the step starts from. A failed issue stays unmet whatever its release does.
 */
export function releasesToOffer(
  step: ReleaseStep,
  unmet: readonly StepNeed[],
  chosen: ReadonlySet<string>,
): OtherRelease[] {
  const from = step === 'production' ? 'CUT' : 'PRODUCTION';
  const offered = new Map<string, OtherRelease>();
  for (const { need } of unmet) {
    const { releaseId } = need;
    if (need.failed || need.stage !== from || releaseId === null || chosen.has(releaseId)) continue;
    offered.set(releaseId, { releaseId, name: releaseName(need) });
  }
  return [...offered.values()].sort((a, b) => a.name.localeCompare(b.name));
}

/** What the dialog showed, sent back: the keys of each release and the pairs, never a bare yes. */
export function stepInput(
  [first, ...also]: readonly ReleaseContents[],
  unmet: readonly StepNeed[],
): ReleaseStepInput {
  const keys = (release: ReleaseContents) => unpassedIssues(release).map((issue) => issue.key);
  return {
    unpassedKeys: keys(first),
    acknowledgedNeeds: unmet.map(({ pair }) => pair),
    ...(also.length > 0 && {
      also: also.map((release) => ({ releaseId: release.releaseId, unpassedKeys: keys(release) })),
    }),
  };
}

/** A check's note, verdict or smoke test, is at most this long. */
export const NOTE_LIMIT = 20_000;
