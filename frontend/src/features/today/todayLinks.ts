/**
 * What each Today item says, what its one action is called and where it goes (plan 051). The eighteen
 * kinds Today shares with `needs-you` keep the addresses `homeLinks.ts` gives them; the two testing
 * kinds open the story's drawer on the Board.
 */
import type { TodayItem, TodayKind } from '../../api/types';
import { formatCount, formatDate, plural } from '../../lib/format';
import { needsYouWaitingLabels, todayKindLabels } from '../../lib/labels';
import { issuePath, needsYouHref } from '../dashboard/homeLinks';

export const todayActionLabels = {
  VERDICT_FAILED: 'Open',
  RETEST: 'Retest',
  RUN_CHECK: 'Check',
  RUN_ASSUMPTION: 'Confirm',
  FINDING: 'Open',
  FINDING_QUESTION: 'Answer',
  AREA_UNOWNED: 'Assign',
  CLOSE_BLOCKED: 'Open',
  ISSUE_BLOCKED: 'Open',
  MERGE_WAITING: 'Open',
  AREA_PROPOSED: 'Review',
  REFINEMENT_ITEMS: 'Review',
  REFINEMENT_QUESTION: 'Answer',
  CASE_REVIEW: 'Review',
  CASE_PROPOSAL: 'Review',
  REVIEW_REQUESTED: 'Review',
  AI_WAITING: 'Open',
  AI_FAILED: 'Open',
  CASES_TO_RUN: 'Start testing',
  CASES_FAILED: 'See what failed',
} satisfies Record<TodayKind, string>;

export const todayActionLabel = (item: TodayItem) =>
  item.kind === 'CASES_TO_RUN' && item.testRunId !== null
    ? 'Continue testing'
    : todayActionLabels[item.kind];

/** The kind in plain words, with how many where it is not the cases that are counted. */
export function todaySentence(item: TodayItem): string {
  const { kind, waitingReason, count } = item;
  const sentence =
    kind === 'AI_WAITING' && waitingReason !== null
      ? needsYouWaitingLabels[waitingReason]
      : todayKindLabels[kind];
  const counted = kind !== 'CASES_TO_RUN' && kind !== 'CASES_FAILED' && count > 1;
  return counted ? `${sentence} (${formatCount(count)})` : sentence;
}

export const storyDrawerPath = (projectId: string, issueKey: string) =>
  `/projects/${projectId}/board?issue=${encodeURIComponent(issueKey)}`;

/** Where the item is resolved. `CASES_TO_RUN` is started in place, so this is its story. */
export function todayHref(item: TodayItem): string {
  const { kind, projectId, issueKey } = item;

  if (kind === 'CASES_TO_RUN' || kind === 'CASES_FAILED') {
    return issueKey === null
      ? `/projects/${projectId}/board`
      : storyDrawerPath(projectId, issueKey);
  }
  return needsYouHref({ ...item, kind });
}

/** The story behind the item, or null where it is about no issue. */
export function storyHref(item: TodayItem): string | null {
  if (item.issueKey === null) return null;
  return item.kind === 'CASES_TO_RUN'
    ? storyDrawerPath(item.projectId, item.issueKey)
    : issuePath(item.issueKey);
}

/** How much testing is waiting. An estimate is shown only when the server could sum every case. */
export function testingSummary(item: TodayItem): string | null {
  if (item.kind === 'CASES_FAILED') return `${plural(item.count, 'case')} failed`;
  if (item.kind !== 'CASES_TO_RUN') return null;

  const cases = `${plural(item.casesToRun ?? item.count, 'case')} to run`;
  return item.estimatedSec === null
    ? cases
    : `${cases}, about ${Math.max(1, Math.round(item.estimatedSec / 60))} min`;
}

export function releaseLine(item: TodayItem): string | null {
  if (item.releaseVersion === null) return null;
  const release = [item.stackName, item.releaseVersion].filter(Boolean).join(' ');
  return item.targetDate === null
    ? `${release}, no target date`
    : `${release}, target ${formatDate(item.targetDate)}`;
}

const TIER_REASONS: Record<number, string> = {
  1: 'Somebody is waiting on you',
  2: 'Your own work is stuck',
  3: 'Work for you to pick up',
};

export function whyNext(item: TodayItem): string {
  return item.owner === 'ANYONE'
    ? 'Nothing waits on you, so this one is open to anyone'
    : (TIER_REASONS[item.tier] ?? 'It waits on you');
}

/** An item carries no id: what it is about names it. */
export const itemKey = (item: TodayItem) =>
  [
    item.kind,
    item.projectId,
    item.issueKey,
    item.releaseId,
    item.runId,
    item.findingId,
    item.reviewId,
    item.waitingReason,
    item.title,
    item.since,
  ].join('|');

/** Twins are numbered, so a list never has one key twice. */
export function withKeys(items: TodayItem[]): { key: string; item: TodayItem }[] {
  const seen = new Map<string, number>();

  return items.map((item) => {
    const about = itemKey(item);
    const twin = seen.get(about) ?? 0;
    seen.set(about, twin + 1);
    return { key: `${about}|${twin}`, item };
  });
}
