/** Plan 045, S5 — a runbook test as it is edited and sent: no React and no requests. */
import { ApiError } from '../../api/client';
import type { CarriedCheck, CarriedCheckInput, RunbookTest, RunbookTestInput } from '../../api/types';

/** The contract's limits. */
export const TITLE_LIMIT = 200;
export const BODY_LIMIT = 10_000;
export const NOTES_LIMIT = 50_000;
export const CARRIES_LIMIT = 50;

export interface TestDraft {
  title: string;
  body: string;
  carries: CarriedCheckInput[];
  /** Keys separated by commas or spaces. */
  caseKeys: string;
  stackId: string | null;
  everyRun: boolean;
  /** Not edited, but the server reads a test without it as not retired. */
  retired: boolean;
  /** The revision the person has been shown; null for a new test. */
  replaces: string | null;
}

export function draftOfTest(test: RunbookTest | undefined): TestDraft {
  return {
    title: test?.title ?? '',
    body: test?.body ?? '',
    carries: test?.carries.map(carriedInput) ?? [],
    caseKeys: test?.caseKeys.join(', ') ?? '',
    stackId: test?.stackId ?? null,
    everyRun: test?.everyRun ?? false,
    retired: test?.retired ?? false,
    replaces: test?.revisionId ?? null,
  };
}

const carriedInput = ({ issueKey, checkId, checkText }: CarriedCheck): CarriedCheckInput => ({
  issueKey,
  checkId,
  checkText,
});

/** The whole test: a member left out would be cleared. */
export function inputOfDraft(draft: TestDraft): RunbookTestInput {
  const { title, body, carries, stackId, everyRun, retired, replaces } = draft;
  return {
    title: title.trim(),
    body: body.trim(),
    carries,
    caseKeys: draft.caseKeys.split(/[\s,]+/).filter(Boolean),
    stackId,
    everyRun,
    retired,
    ...(replaces !== null && { replaces }),
  };
}

/** The test as it is, with `change` made: what Retire, Restore and Restore this text send. */
export function inputOfTest(test: RunbookTest, change: Partial<RunbookTestInput>): RunbookTestInput {
  return {
    title: test.title,
    body: test.body,
    carries: test.carries.map(carriedInput),
    caseKeys: test.caseKeys,
    stackId: test.stackId,
    everyRun: test.everyRun,
    retired: test.retired,
    replaces: test.revisionId,
    ...change,
  };
}

/** Why Save waits, or null when it need not. */
export function testBlocker({ title, body, carries }: TestDraft): string | null {
  if (title.trim() === '') return 'Give the test a title.';
  if (title.trim().length > TITLE_LIMIT) return 'The title is over 200 characters.';
  if (body.trim().length > BODY_LIMIT) return 'The text is over 10,000 characters.';
  if (carries.length > CARRIES_LIMIT) return 'A test carries at most 50 checks.';
  return null;
}

/** The issue as a whole, added once. */
export function withWholeIssue(
  carries: CarriedCheckInput[],
  issueKey: string,
): CarriedCheckInput[] {
  const key = issueKey.trim().toUpperCase();
  if (key === '' || carries.some((held) => held.issueKey === key && !held.checkId)) return carries;
  return [...carries, { issueKey: key, checkId: null, checkText: null }];
}

export const isChangedSince = (error: unknown) =>
  error instanceof ApiError && error.problemType === 'runbook-changed';
