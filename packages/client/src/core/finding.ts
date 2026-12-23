/**
 * What both adapters refuse before sending a finding, and how one is found by its number — plan 046 T1.
 *
 * An update is the whole report, and the server drops a member it does not know without a word: a
 * misspelled member would clear the one it meant. So a report is checked member by member here.
 * Lengths and values are the server's to refuse.
 */
import type { TcmsClient } from '../client.js';
import { TcmsClientError } from '../errors.js';
import type { TcmsRequestOptions } from '../http.js';
import type { components } from '../schema.js';
import { draftsBeside } from './files.js';
import { isUuid } from './identifiers.js';
import { MAX_PAGE_SIZE, hasMore } from './paging.js';

type Schemas = components['schemas'];

/** `FindingReport.draftIds`, and the files one finding holds: at most twenty. */
export const MAX_FINDING_FILES = 20;

export const FINDING_STATUSES = ['OPEN', 'LOGGED', 'CLOSED'] as const satisfies readonly Schemas['FindingStatus'][];

/** The 403 of a finding has a cause the key alone would not tell. */
export const FINDING_REPORT_RULE =
  'recording and completing a finding needs `project:contribute` (a file also needs `issue:write`), '
  + 'and a token does it only on a run its own person started. A note may go on any finding.';

/** `FindingReport`: the members a report has. */
export const FINDING_REPORT_MEMBERS = [
  'title', 'kind', 'severity', 'steps', 'expected', 'decidedBy', 'actual', 'environment', 'build',
  'account', 'noFileReason', 'foundInKey', 'testId', 'stillFails', 'stackId', 'sameAsKey', 'draftIds',
] as const satisfies readonly (keyof Schemas['FindingReport'])[];

/** An id that is about to become a path segment or a query value, named as the caller would name it. */
export function requireFindingId(value: string, what: string): string {
  if (!isUuid(value)) {
    throw new TcmsClientError(`${what} is an id (a UUID), not '${value}'.`);
  }
  return value;
}

/**
 * A report as a new finding (`create`) or as what an open one should now be (`update`), which also
 * names the `rowVersion` that was read. `runId` is not a member: it is named beside the report.
 */
export function findingReportInput(value: unknown, mode: 'create'): Schemas['FindingReport'];
export function findingReportInput(value: unknown, mode: 'update'): Schemas['FindingUpdate'];
export function findingReportInput(
  value: unknown,
  mode: 'create' | 'update',
): Schemas['FindingReport'] | Schemas['FindingUpdate'] {
  if (value === null || typeof value !== 'object' || Array.isArray(value)) {
    throw new TcmsClientError('A finding report must be a JSON object.');
  }
  const report = value as Record<string, unknown>;
  const members: readonly string[] = mode === 'update'
    ? [...FINDING_REPORT_MEMBERS, 'rowVersion']
    : FINDING_REPORT_MEMBERS;
  const unknown = Object.keys(report).filter((name) => !members.includes(name));
  if (unknown.length > 0) {
    throw new TcmsClientError(
      `A finding report has no member ${unknown.map((name) => `'${name}'`).join(', ')}. It takes: `
        + `${members.join(', ')}. Nothing was sent.`,
    );
  }
  for (const name of ['title', 'kind'] as const) {
    const given = report[name];
    if (typeof given !== 'string' || given.trim() === '') {
      throw new TcmsClientError(`A finding report needs \`${name}\`. Nothing was sent.`);
    }
  }
  const rowVersion = report['rowVersion'];
  if (mode === 'update' && (!Number.isInteger(rowVersion) || (rowVersion as number) < 1)) {
    throw new TcmsClientError(
      'Replacing a finding needs `rowVersion`: the number you read on it. Nothing was sent.',
    );
  }
  const drafts = report['draftIds'];
  if (drafts !== undefined) {
    if (!Array.isArray(drafts) || drafts.some((id) => typeof id !== 'string')) {
      throw new TcmsClientError('`draftIds` must be an array of draft ids.');
    }
    for (const id of drafts as string[]) requireFindingId(id, 'A draft id');
  }
  return report as Schemas['FindingReport'];
}

/**
 * The report with the paths uploaded as drafts and added to its `draftIds`. With no path and no draft
 * it is answered as given.
 */
export async function uploadFindingFiles<T extends Schemas['FindingReport']>(
  client: TcmsClient,
  projectId: () => Promise<string> | string,
  report: T,
  paths: readonly string[],
  request: TcmsRequestOptions,
): Promise<T> {
  const draftIds = await draftsBeside(client, projectId, paths, report.draftIds ?? [], {
    max: MAX_FINDING_FILES,
    refusal: `A finding takes at most ${String(MAX_FINDING_FILES)} files. Nothing was sent.`,
  }, request);
  return draftIds.length === 0 ? report : { ...report, draftIds };
}

/**
 * Finding `number` of a release. A person names a finding by its number and the API by its id, so the
 * release's list is read, by number, until it is found.
 */
export async function findingNumbered(
  client: TcmsClient,
  projectId: string,
  releaseId: string,
  number: number,
  request: TcmsRequestOptions,
): Promise<Schemas['FindingSummary']> {
  for (let page = 0; ; page += 1) {
    const found = await client.GET('/projects/{projectId}/findings', {
      params: { path: { projectId }, query: { releaseId, page, size: MAX_PAGE_SIZE } },
      tcms: request,
    });
    const row = found.items.find((candidate) => candidate.number === number);
    if (row) return row;
    if (!hasMore(found) || found.items.length === 0) {
      throw new TcmsClientError(`This release has no finding ${String(number)}. Its list names them.`);
    }
  }
}
