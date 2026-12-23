/**
 * How `issue cases` prints — plan 047 T1: the linked cases, what waits for review, and, for a
 * release, each linked case's result.
 *
 * Titles and reasons are other people's (or a model's) text: each stays on its own line, under its
 * case, without its control characters. Accepting, rejecting and asking for suggestions are a
 * signed-in person's, so nothing here offers a command for them.
 */
import { type components } from '@tcms/client';

import { asData, show, showDate, table, type Output } from './output.js';

type LinkedCase = components['schemas']['IssueTestCase'];
type Suggestion = components['schemas']['CaseSuggestion'];
type Proposal = components['schemas']['AiProposalSummary'];
type ReleaseCase = components['schemas']['ReleaseCase'];
type ReleaseCases = components['schemas']['ReleaseIssueCases'];

const OUTCOME_WORDS = {
  PASSED: 'passed',
  FAILED: 'failed',
  BLOCKED_OR_SKIPPED: 'blocked or skipped',
  NOT_RUN: 'not run',
  STALE: 'stale: from before the last change, not counted',
} satisfies Record<ReleaseCase['outcome'], string>;

const VERDICT_WORDS = {
  PASS: 'passed',
  FAIL: 'failed',
} satisfies Record<NonNullable<ReleaseCases['suggestedResult']>, string>;

function noneLinked(out: Output, key: string): void {
  out.line(`${key} has no linked test cases. Link them with: tcms issue cases set ${key} --case TC-311`);
}

export function printLinked(out: Output, key: string, rows: readonly LinkedCase[]): void {
  out.line('Linked');
  table(out, rows, [
    { header: 'CASE', value: (row) => show(row.caseKey) },
    { header: 'TITLE', value: (row) => asData(row.title) },
    // Null for a case nothing has ever executed, and printed as such: three nulls is a real
    // state the contract requires be distinguishable from an endpoint that serves nothing.
    { header: 'LAST RESULT', value: (row) => show(row.lastResultKind) },
    { header: 'EXECUTED', value: (row) => showDate(row.lastExecutedAt) },
    { header: 'VERSION', value: (row) => show(row.lastReleaseVersion) },
  ]);

  if (rows.length === 0) {
    out.line();
    noneLinked(out, key);
  }
}

function resultLine(row: ReleaseCase): string {
  const where = [
    ...(row.runKey ? [row.runKey] : []),
    ...(row.executedBy ? [asData(row.executedBy.displayName)] : []),
    ...(row.executedAt ? [showDate(row.executedAt)] : []),
  ];
  // A stale result keeps what it was, beside the words that say it does not count.
  const was = row.outcome === 'STALE' && row.statusKind ? ` (was ${row.statusKind.toLowerCase()})` : '';
  return `${OUTCOME_WORDS[row.outcome]}${was}${where.length > 0 ? ` — ${where.join(', ')}` : ''}`;
}

/** The linked cases as one release reads them, in place of the table of latest results. */
export function printResults(out: Output, key: string, release: string, results: ReleaseCases): void {
  out.line(`Linked — results for ${asData(release)}`);
  if (results.cases.length === 0) noneLinked(out, key);
  for (const row of results.cases) {
    out.line(`${row.caseKey}  ${asData(row.title)}`);
    out.line(`    ${resultLine(row)}`);
  }

  if (results.suggestedResult || results.openRun) {
    out.line();
    if (results.suggestedResult) {
      out.line(`These results say: ${VERDICT_WORDS[results.suggestedResult]}. Record the verdict in the web app.`);
    }
    if (results.openRun) out.line(`Unfinished run holding these cases: ${results.openRun.runKey}`);
  }
}

/** Suggested existing cases, then proposed new ones. Silent when nothing waits. */
export function printWaiting(
  out: Output,
  suggestions: readonly Suggestion[],
  proposals: readonly Proposal[],
): void {
  if (suggestions.length > 0) {
    out.line();
    out.line('Waiting for review');
    for (const each of suggestions) {
      out.line(`${each.caseKey}  ${asData(each.caseTitle)}`);
      out.line(`    Why: ${asData(each.reason)}`);
    }
  }

  if (proposals.length > 0) {
    out.line();
    out.line('New cases waiting for review');
    for (const each of proposals) {
      out.line(`${each.id}  ${asData(each.title)}`);
      if (each.reason) out.line(`    Why: ${asData(each.reason)}`);
    }
  }

  if (suggestions.length > 0 || proposals.length > 0) {
    out.line();
    out.line('Accept or reject them in the web app.');
  }
}
