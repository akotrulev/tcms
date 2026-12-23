/**
 * How a part's sheet prints, and how `release pack-save`'s flags read — plan 044 T1.
 *
 * Titles, notes, sheets and questions are other people's text. Each line keeps its place under its
 * issue, indented, and loses its control characters, so none of it can pose as the next issue or
 * drive the terminal.
 */
import { type components } from '@tcms/client';

import { UsageError } from './context.js';
import { whereItStands } from './needs.js';
import { asBlock, asData, show, showDate, type Output } from './output.js';
import { AREA_STATE_WORDS, RESULT_WORDS, STATE_WORDS, SURFACE_WORDS } from './releaseContents.js';
import { OUTCOME_WORDS } from './runbook.js';

type Pack = components['schemas']['ReleasePack'];
type PackIssue = components['schemas']['PackIssue'];
type PackEntry = components['schemas']['PackEntry'];
type PackQuestion = components['schemas']['PackQuestion'];
type PackCheck = components['schemas']['PackCheck'];

/** `question::assumption`, split at the first `::`, so an assumption may hold one. */
export function packQuestions(flags: readonly string[]): PackQuestion[] {
  return flags.map((raw) => {
    const at = raw.indexOf('::');
    const question = at < 0 ? '' : raw.slice(0, at).trim();
    const assume = at < 0 ? '' : raw.slice(at + 2).trim();
    if (question === '' || assume === '') {
      throw new UsageError(
        `--question takes "question::assumption", with both sides filled, not '${raw}'.`,
      );
    }
    return { question, assume };
  });
}

function indented(out: Output, indent: string, text: string): void {
  for (const line of asBlock(text).split('\n')) out.line(line === '' ? '' : `${indent}${line}`);
}

export function printPack(out: Output, pack: Pack): void {
  const part = pack.parts > 1 ? `, part ${String(pack.part)} of ${String(pack.parts)}` : '';
  out.line(
    `${asData(pack.stackName)} ${asData(pack.version)} — ${asData(pack.areaName ?? 'No area')}${part}`,
  );
  out.line(`Owner: ${asData(show(pack.owner?.displayName))}`);
  out.line(`Testing: ${AREA_STATE_WORDS[pack.testState]}`);
  if (pack.evidenceOnly) out.line('Close by evidence: nothing to run in this part.');

  if (pack.note !== null) {
    out.line();
    out.line('Tester note:');
    indented(out, '    ', pack.note);
  }

  for (const issue of pack.issues) {
    out.line();
    printIssue(out, issue);
  }
}

function printIssue(out: Output, issue: PackIssue): void {
  out.line(`${issue.key}  ${asData(issue.title)}`);
  out.line(`    Test: ${STATE_WORDS[issue.testState]}${issue.mustTest ? ' — must-test' : ''}`);
  for (const link of issue.needs) {
    out.line(`    Needs ${link.key} — ${whereItStands(link)}${link.behind ? ' — behind' : ''}`);
  }
  if (issue.failed) {
    const verdict = issue.failed;
    const surface = verdict.checked ? ` (${SURFACE_WORDS[verdict.checked]})` : '';
    out.line(
      `    Verdict: ${RESULT_WORDS[verdict.result]}${surface} by `
        + `${asData(verdict.recordedBy.displayName)}, ${showDate(verdict.recordedAt)}`,
    );
    if (verdict.note) indented(out, '        ', verdict.note);
  }
  printEntry(out, issue.entry);
  printChecks(out, issue.checks);
}

/** Plan 045: each check line with the `checkId` a runbook test carries it by, and the tests that do. */
function printChecks(out: Output, checks: readonly PackCheck[]): void {
  if (checks.length === 0) return;
  out.line('    Checks:');
  for (const check of checks) {
    const tests = check.tests.map((test) => (test.outcome ? `${test.key} ${OUTCOME_WORDS[test.outcome]}` : test.key));
    out.line(`      ${asData(check.checkId)}  ${asData(check.text)} — ${tests.join(', ') || 'no test'}`);
  }
}

function printEntry(out: Output, entry: PackEntry | null): void {
  if (entry === null) {
    out.line('    Sheet: not written');
    return;
  }

  const who = entry.held
    ? `edited by ${asData(show(entry.editedBy?.displayName))} — held`
    : `drafted by ${asData(entry.writtenBy.displayName)}`;
  const marks = [
    ...(entry.evidenceOnly ? ['evidence only'] : []),
    ...(entry.noScreen ? ['no screen shows it'] : []),
    ...(entry.changedSince ? ['the issue changed since this was written'] : []),
    ...(entry.beforeFix ? ['written before the fix'] : []),
    ...(entry.redraftRequested ? ['redraft asked'] : []),
  ];
  out.line(`    Sheet: ${who}, ${showDate(entry.writtenAt)}`);
  if (marks.length > 0) out.line(`    Marks: ${marks.join('; ')}`);
  indented(out, '        ', entry.body);

  if (entry.questions.length === 0) return;
  out.line('    Open questions:');
  entry.questions.forEach((open, index) => {
    out.line(`      ${String(index + 1)}. ${asData(open.question)}`);
    out.line(`         Assume: ${asData(open.assume)}`);
  });
}
