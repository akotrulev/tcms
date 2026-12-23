/**
 * What both adapters refuse before sending a runbook or a runbook run — plan 045 T1.
 *
 * Every rule here is one the server applies too, or one whose breach the server cannot see: a member
 * of a body it does not know is dropped without a word, and on a runbook test a dropped member is a
 * member cleared, since an update is the whole test.
 */
import type { TcmsClient } from '../client.js';
import { TcmsClientError } from '../errors.js';
import type { TcmsRequestOptions } from '../http.js';
import type { components } from '../schema.js';
import { openLocalFiles, uploadDrafts } from './files.js';
import { isUuid } from './identifiers.js';

type Schemas = components['schemas'];

/** The 403 of a run has two causes the key alone would not tell apart. */
export const RUN_REPORT_RULE =
  'only the person who started a run reports to it, and reporting needs `project:contribute` (a file '
  + 'also needs `issue:write`). Start a run of your own.';

/** `RunResultInput.draftIds` and one result's files: at most ten. */
export const MAX_RUN_FILES = 10;

export const RUN_OUTCOMES = ['PASSED', 'FAILED', 'NOT_RUN'] as const satisfies readonly Schemas['RunResultOutcome'][];
export const RUN_SURFACES = ['SCREEN', 'API_ONLY'] as const satisfies readonly Schemas['RunSurface'][];

/** An id that is about to become a path segment, named as the caller would name it. */
export function requireRunbookId(value: string, what: string): string {
  if (!isUuid(value)) {
    throw new TcmsClientError(
      `${what} is an id (a UUID), not '${value}'. A test's key, such as T1, and a run's number are `
        + 'not ids: reading the runbook or the runs gives the id.',
    );
  }
  return value;
}

/** `value` as an object holding only `members`, so a misspelled one is refused and not dropped. */
function membersOf(value: unknown, members: readonly string[], what: string): Record<string, unknown> {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) {
    throw new TcmsClientError(`${what} must be a JSON object.`);
  }
  const unknown = Object.keys(value).filter((name) => !members.includes(name));
  if (unknown.length > 0) {
    throw new TcmsClientError(
      `${what} has no member ${unknown.map((name) => `'${name}'`).join(', ')}. It takes: `
        + `${members.join(', ')}. Nothing was sent.`,
    );
  }
  return value as Record<string, unknown>;
}

/** The same over a list member; absent stays absent. */
function eachOf(value: unknown, members: readonly string[], what: string): void {
  if (value === undefined) return;
  if (!Array.isArray(value)) throw new TcmsClientError(`${what} must be an array.`);
  for (const item of value) membersOf(item, members, `An item of ${what}`);
}

const TEST_MEMBERS = [
  'title', 'body', 'carries', 'caseKeys', 'stackId', 'everyRun', 'retired', 'replaces',
] as const;

/**
 * A `RunbookTestInput`, for a new test (`testId` undefined) or over an existing one.
 *
 * `replaces` is what tells the two apart from the body's side, so a change sent without the test's id
 * is refused here: the server would not read `replaces` and would add a second test.
 */
export function runbookTestInput(
  value: unknown,
  testId: string | undefined,
  asTestId: string,
): Schemas['RunbookTestInput'] {
  const test = membersOf(value, TEST_MEMBERS, 'A runbook test');
  for (const name of ['title', 'body'] as const) {
    if (typeof test[name] !== 'string') {
      throw new TcmsClientError(`A runbook test needs \`${name}\`, a string. Nothing was sent.`);
    }
  }
  eachOf(test['carries'], ['issueKey', 'checkId', 'checkText'], '`carries`');

  const replaces = test['replaces'];
  if (testId === undefined && replaces !== undefined && replaces !== null) {
    throw new TcmsClientError(
      `\`replaces\` changes a test that exists: name it with ${asTestId}, or drop \`replaces\` to add `
        + 'a new test. Nothing was sent.',
    );
  }
  if (testId !== undefined && (typeof replaces !== 'string' || replaces === '')) {
    throw new TcmsClientError(
      'A change to a test needs `replaces`: the test\'s `revisionId` as you read it. Nothing was sent.',
    );
  }
  return test as Schemas['RunbookTestInput'];
}

/** A `RunFinish`. Every member is optional, so a misspelled one would otherwise read as none. */
export function runFinishInput(value: unknown): Schemas['RunFinish'] {
  const finish = membersOf(value, ['issues', 'assumptions', 'deviations', 'leftBehind'], 'A run finish');
  eachOf(finish['issues'], ['key', 'result', 'note'], '`issues`');
  eachOf(finish['assumptions'], ['issueKey', 'question', 'assumed', 'answer'], '`assumptions`');
  eachOf(finish['deviations'], ['what', 'why'], '`deviations`');
  return finish as Schemas['RunFinish'];
}

/** The outcome and surface of a result: a surface for passed and failed, none for not run. */
export function runOutcome(
  outcome: string,
  checked: string | undefined,
): { outcome: Schemas['RunResultOutcome']; checked?: Schemas['RunSurface'] } {
  if (!(RUN_OUTCOMES as readonly string[]).includes(outcome)) {
    throw new TcmsClientError(`The outcome is one of ${RUN_OUTCOMES.join(', ')}, not '${outcome}'.`);
  }
  if (outcome === 'NOT_RUN') {
    if (checked !== undefined) {
      throw new TcmsClientError('A test that was not run takes no `checked`: nothing was looked at.');
    }
    return { outcome };
  }
  if (checked === undefined || !(RUN_SURFACES as readonly string[]).includes(checked)) {
    throw new TcmsClientError(
      `A ${outcome} result needs \`checked\`, one of ${RUN_SURFACES.join(', ')}: what was looked at.`,
    );
  }
  return { outcome: outcome as Schemas['RunResultOutcome'], checked: checked as Schemas['RunSurface'] };
}

/**
 * The paths of a result, uploaded as drafts, and their ids. Every path is opened before the first byte
 * is sent, and `already` is the drafts the caller named beside them.
 */
export async function uploadRunFiles(
  client: TcmsClient,
  projectId: () => Promise<string> | string,
  paths: readonly string[],
  already: readonly string[],
  request: TcmsRequestOptions,
): Promise<string[]> {
  for (const id of already) requireRunbookId(id, 'A draft id');
  if (paths.length + already.length > MAX_RUN_FILES) {
    throw new TcmsClientError(`A result takes at most ${String(MAX_RUN_FILES)} files.`);
  }
  if (paths.length === 0) return [...already];
  const files = await openLocalFiles(paths);
  const drafts = await uploadDrafts(client, await projectId(), files, request);
  return [...already, ...drafts.map((draft) => draft.id)];
}
