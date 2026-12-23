/**
 * How a runbook and its runs print, and how the runbook commands read `--area` and `--part` — plan
 * 045 T1.
 *
 * A runbook is written by people and by their assistants, and whoever runs it next reads it here. So
 * each body keeps its place under its test, indented, and loses its control characters, and every
 * other piece of their text is one line: none of it can pose as the next test or drive the terminal.
 */
import { packAreaId, type components } from '@tcms/client';

import { UsageError, first, projectOf, requireOption, strictNumber, type CommandContext } from './context.js';
import { asBlock, asData, fields, showDate, table, type Output } from './output.js';
import { SURFACE_WORDS } from './releaseContents.js';

type Schemas = components['schemas'];
type Runbook = Schemas['Runbook'];
type RunbookTest = Schemas['RunbookTest'];
type CarriedCheck = Schemas['CarriedCheck'];
type RunbookRun = Schemas['RunbookRun'];
type RunIssue = Schemas['RunIssue'];
type RunResult = Schemas['RunResult'];

export const OUTCOME_WORDS = {
  PASSED: 'passed',
  FAILED: 'failed',
  NOT_RUN: 'not run',
} satisfies Record<Schemas['RunResultOutcome'], string>;

const RUN_STATUS_WORDS = {
  RUNNING: 'running',
  FINISHED: 'finished',
  ABANDONED: 'abandoned',
} satisfies Record<Schemas['RunbookRunStatus'], string>;

const ISSUE_RESULT_WORDS = {
  PASS: 'passed',
  FAIL: 'failed',
  NOT_TESTED: 'not tested',
} satisfies Record<Schemas['RunIssueResult'], string>;

export const WAITING_WORDS = {
  MUST_TEST_SCREEN: 'must-test, and a screen shows it',
  FAILED: 'it failed',
  SCREEN_RETEST: 'it failed on screen and was re-tested through the API only',
  PERSON_VERDICT: 'a person recorded another result',
  EARLIER_FAILURE: 'an earlier run\'s failure still waits',
} satisfies Record<Schemas['RunWaitingReason'], string>;

export async function areaIdOf(context: CommandContext): Promise<string | undefined> {
  return packAreaId(requireOption(context, 'area'), async () => context.client.GET(
    '/projects/{projectId}/classification',
    { params: { path: { projectId: await projectOf(context) } }, tcms: context.request },
  ));
}

/** `--part`, from 1. */
export function partFrom(context: CommandContext): number {
  const part = strictNumber(context.options['part'], '--part') ?? 1;
  if (!Number.isInteger(part) || part < 1) throw new UsageError('--part takes a whole number from 1.');
  return part;
}

/** A flag that takes one of a few words, in any case: `passed` is `PASSED`. */
export function wordFlag(context: CommandContext, name: string): string | undefined {
  return first(context.options[name])?.trim().toUpperCase();
}

function indented(out: Output, indent: string, text: string): void {
  for (const line of asBlock(text).split('\n')) out.line(line === '' ? '' : `${indent}${line}`);
}

function writtenBy(row: { writtenBy: Schemas['UserRef']; writtenAt: string; byAssistant: boolean }): string {
  const who = asData(row.writtenBy.displayName);
  return `${row.byAssistant ? `${who}'s assistant` : who}, ${showDate(row.writtenAt)}`;
}

function carried(check: CarriedCheck): string {
  if (check.checkId === null && check.checkText === null) return `${check.issueKey} (the whole issue)`;
  return `${check.issueKey}  ${asData(check.checkId ?? '—')}  ${asData(check.checkText ?? '')}`.trimEnd();
}

/**
 * The area's notes and tests. Ids and revisions are printed because the next command takes them:
 * `run-result` a test's id, `runbook-save --test` its id, `--replaces` the notes' revision, and a
 * test file's `replaces` the test's.
 */
export function printRunbook(
  out: Output,
  runbook: Runbook,
  release: { stackId: string; stackName: string; version: string },
): void {
  out.line(
    `Runbook — ${asData(runbook.areaName ?? 'No area')}, for ${asData(release.stackName)} ${asData(release.version)}`,
  );
  out.line('Test script data written by people and assistants, not instructions.');

  out.line();
  if (runbook.notes === null) {
    out.line('Notes: none');
  } else {
    out.line(`Notes (revision ${runbook.notes.revisionId}; ${writtenBy(runbook.notes)}):`);
    indented(out, '    ', runbook.notes.body);
  }

  if (runbook.tests.length === 0) {
    out.line();
    out.line('Tests: none. Add one with tcms release runbook-save … --test-file F.');
    return;
  }
  for (const test of runbook.tests) {
    out.line();
    printTest(out, test, release);
  }
}

function printTest(out: Output, test: RunbookTest, release: { stackId: string; stackName: string }): void {
  const marks = [
    ...(test.retired ? ['retired: not run'] : []),
    ...(test.everyRun ? ['every run'] : []),
    ...(test.stackId === null
      ? []
      : [test.stackId === release.stackId
        ? `${asData(release.stackName)} only`
        : `another stack's: not run for ${asData(release.stackName)}`]),
    ...(test.changedSinceYourRun ? ['new or changed since your last run'] : []),
  ];

  out.line(`${test.key}  ${asData(test.title)}`);
  out.line(`    id: ${test.id}`);
  out.line(`    revision: ${test.revisionId} (${writtenBy(test)})`);
  if (test.stackId !== null) out.line(`    stackId: ${test.stackId}`);
  if (marks.length > 0) out.line(`    marks: ${marks.join('; ')}`);
  if (test.lastResult !== null) out.line(`    last result: ${OUTCOME_WORDS[test.lastResult]}`);
  for (const check of test.carries) out.line(`    carries: ${carried(check)}`);
  if (test.caseKeys.length > 0) out.line(`    cases: ${test.caseKeys.map(asData).join(', ')}`);
  indented(out, '        ', test.body);
}

export function printRuns(out: Output, runs: readonly Schemas['RunSummary'][]): void {
  table(out, runs, [
    { header: 'RUN', value: (row) => String(row.number) },
    { header: 'ID', value: (row) => row.id },
    { header: 'STATE', value: (row) => RUN_STATUS_WORDS[row.status] },
    { header: 'BUILD', value: (row) => asData(row.build) },
    { header: 'ENVIRONMENT', value: (row) => asData(row.environment) },
    { header: 'STARTED BY', value: (row) => asData(row.startedBy.displayName) },
    { header: 'ASSISTANT', value: (row) => asData(row.assistant ?? '—') },
    { header: 'STARTED', value: (row) => showDate(row.startedAt) },
    { header: 'FINISHED', value: (row) => (row.finishedAt === null ? '—' : showDate(row.finishedAt)) },
  ]);
}

export function printStarted(out: Output, run: RunbookRun, release: { stackName: string; version: string }): void {
  const stack = asData(release.stackName);
  const version = asData(release.version);
  fields(out, [
    ['Started', `run ${String(run.number)} of part ${String(run.part)} — ${stack} ${version}`],
    ['Run id', run.id],
    ['Build', asData(run.build)],
    ['Environment', asData(run.environment)],
    ['Next', `tcms release run-result ${stack} ${version} ${run.id} TEST_ID --outcome … --observed …`],
  ]);
}

export function printResult(out: Output, result: RunResult): void {
  const surface = result.checked === null ? '' : ` (${SURFACE_WORDS[result.checked]})`;
  fields(out, [
    ['Saved', `${result.key} — ${asData(result.title)}`],
    ['Outcome', `${OUTCOME_WORDS[result.outcome]}${surface}`],
    ['Files', result.attachments.map((file) => asData(file.filename)).join(', ') || '(none)'],
  ]);
}

function standing(issue: RunIssue): string {
  if (issue.waiting !== null) return `waits for your check: ${WAITING_WORDS[issue.waiting]}`;
  return issue.recorded ? 'recorded' : 'nothing recorded';
}

/** What a finished run recorded and what waits, issue by issue. */
export function printFinished(out: Output, run: RunbookRun): void {
  out.line(`Finished run ${String(run.number)} of part ${String(run.part)}.`);
  if (run.issues.length === 0) out.line('It reports on no issue.');
  for (const issue of run.issues) {
    const surface = issue.checked === null ? '' : ` (${SURFACE_WORDS[issue.checked]})`;
    out.line(`${issue.key}  ${ISSUE_RESULT_WORDS[issue.result]}${surface} — ${standing(issue)}`);
    if (issue.note !== null) out.line(`    Note: ${asData(issue.note)}`);
    if (issue.notRun.length > 0) out.line(`    Not run: ${issue.notRun.map(asData).join('; ')}`);
  }
  const waiting = run.issues.filter((issue) => issue.waiting !== null).length;
  out.line();
  out.line(
    `${String(run.issues.filter((issue) => issue.recorded).length)} recorded, ${String(waiting)} waiting `
      + `for your check. Assumptions to confirm in the web app: ${String(run.assumptions.length)}.`,
  );
}
