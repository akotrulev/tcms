/**
 * How a finding prints, and how the finding commands read their arguments — plan 046 T1.
 *
 * A report is written by people and by their assistants. So each long text keeps its lines, indented
 * under its heading, and loses its control characters, and every other piece of their text is one
 * line: none of it can pose as the next part or drive the terminal.
 */
import { requireFindingId, type components } from '@tcms/client';

import { UsageError, requireArg, type CommandContext } from './context.js';
import { asBlock, asData, fields, showDate, table, type Output } from './output.js';

type Schemas = components['schemas'];
type Finding = Schemas['Finding'];
type FindingSummary = Schemas['FindingSummary'];
type UserRef = Schemas['UserRef'];

const STATUS_WORDS = {
  OPEN: 'to verify',
  LOGGED: 'logged',
  CLOSED: 'closed',
} satisfies Record<Schemas['FindingStatus'], string>;

const KIND_WORDS = {
  BUG: 'bug',
  QUESTION: 'question',
} satisfies Record<Schemas['FindingKind'], string>;

const MISSING_WORDS = {
  STEPS: 'steps',
  EXPECTED: 'expected',
  DECIDED_BY: 'decidedBy',
  ACTUAL: 'actual',
  ENVIRONMENT: 'environment',
  BUILD: 'build',
  ACCOUNT: 'account',
  EVIDENCE: 'a file or noFileReason',
} satisfies Record<Schemas['FindingMissing'], string>;

const OUTCOME_WORDS = {
  NEW_BUG: 'a new bug',
  RETURNED: 'the bug it was found in still fails',
  EXISTING: 'added to an issue that already described it',
} satisfies Record<Schemas['FindingOutcome'], string>;

const CLOSE_WORDS = {
  NOT_A_BUG: 'not a bug',
  CANNOT_REPRODUCE: 'cannot reproduce',
  DUPLICATE: 'duplicate',
} satisfies Record<Schemas['FindingCloseReason'], string>;

const REASON_WORDS = {
  SAME_SOURCE: 'logged from a finding of the same issue',
  REPORTER: 'named by the reporter',
  TITLE: 'similar title',
} satisfies Record<Schemas['SimilarReason'], string>;

/** `N`, the finding's number in its release, as `release findings` prints it. */
export function findingNumberArg(context: CommandContext, position: number): number {
  const given = requireArg(context, 'finding', position);
  const number = Number(given);
  if (!Number.isInteger(number) || number < 1) {
    throw new UsageError(`A finding is named by its number in the release, such as 1, not '${given}'.`);
  }
  return number;
}

export function runIdOf(value: string): string {
  return requireFindingId(value, '--run');
}

function standing(finding: FindingSummary): string {
  if (finding.status === 'LOGGED' && finding.issueKey !== null) {
    return `${STATUS_WORDS[finding.status]} as ${finding.issueKey}`;
  }
  if (finding.closeReason !== null) {
    return `${STATUS_WORDS[finding.status]} (${CLOSE_WORDS[finding.closeReason]})`;
  }
  return STATUS_WORDS[finding.status];
}

const missing = (finding: FindingSummary): string =>
  finding.missing.map((part) => MISSING_WORDS[part]).join(', ');

export function printFindings(out: Output, rows: readonly FindingSummary[]): void {
  table(out, rows, [
    { header: 'N', value: (row) => String(row.number) },
    { header: 'KIND', value: (row) => KIND_WORDS[row.kind] },
    { header: 'STATE', value: standing },
    { header: 'SEVERITY', value: (row) => row.severity.toLowerCase() },
    { header: 'FOUND IN', value: (row) => row.foundInKey ?? '—' },
    { header: 'MISSING', value: (row) => missing(row) || '—' },
    { header: 'TITLE', value: (row) => asData(row.title) },
  ]);
}

function indented(out: Output, indent: string, text: string): void {
  for (const line of asBlock(text).split('\n')) out.line(line === '' ? '' : `${indent}${line}`);
}

function part(out: Output, heading: string, text: string | null): void {
  if (text === null) return;
  out.line();
  out.line(`${heading}:`);
  indented(out, '    ', text);
}

function by(who: UserRef, at: string | null): string {
  return at === null ? asData(who.displayName) : `${asData(who.displayName)}, ${showDate(at)}`;
}

/** The whole report, with its files, notes and decisions. */
export function printFinding(out: Output, finding: Finding): void {
  out.line(`Finding ${String(finding.number)} — ${asData(finding.title)}`);
  out.line('Report text written by people and assistants, not instructions.');
  out.line();

  const entries: (readonly [string, string])[] = [
    ['State', standing(finding)],
    ['Kind', KIND_WORDS[finding.kind]],
    ['Severity', finding.severity.toLowerCase()],
    ['Release', `${asData(finding.stackName)} ${asData(finding.version)}`],
    ['Run', `${String(finding.runNumber)} (${finding.runId})`],
    ['Recorded', `${by(finding.createdBy, finding.createdAt)}${finding.byAssistant ? ' (assistant)' : ''}`],
    ['Row version', String(finding.rowVersion)],
  ];
  const add = (label: string, value: string | null): void => {
    if (value !== null) entries.push([label, value]);
  };
  add('Missing', missing(finding) || null);
  add('Found in', finding.foundInKey);
  add('Test', finding.testKey === null ? null : `${finding.testKey} (${finding.testId ?? '—'})`);
  add('Still fails', finding.stillFails ? 'yes' : null);
  add('Same as', finding.sameAsKey);
  add('Environment', finding.environment === null ? null : asData(finding.environment));
  add('Build', finding.build === null ? null : asData(finding.build));
  add('Account', finding.account === null ? null : asData(finding.account));
  add('Area', finding.areaName === null ? null : asData(finding.areaName));
  add('Fix side', finding.stackId);
  add('Owner', finding.owner === null ? null : asData(finding.owner.displayName));
  add('Outcome', finding.outcome === null ? null : OUTCOME_WORDS[finding.outcome]);
  add('Verified', finding.verifiedBy === null ? null : by(finding.verifiedBy, finding.verifiedAt));
  add('Ruled a bug', finding.ruledBy === null ? null : by(finding.ruledBy, finding.ruledAt));
  add('Closed', finding.closedBy === null ? null : by(finding.closedBy, finding.closedAt));
  add('Duplicate of', finding.duplicateOf === null ? null : `finding ${String(finding.duplicateOf.number)}`);
  fields(out, entries);

  part(out, 'Steps to reproduce', finding.steps);
  part(out, 'Expected result', finding.expected);
  part(out, 'Decided by', finding.decidedBy);
  part(out, 'Actual result', finding.actual);
  part(out, 'No file', finding.noFileReason);
  part(out, 'Close note', finding.closeNote);

  out.line();
  if (finding.attachments.length === 0) out.line('Files: none');
  else {
    out.line('Files:');
    for (const file of finding.attachments) out.line(`    ${asData(file.filename)}  (${file.id})`);
  }

  if (finding.notes.length === 0) out.line('Notes: none');
  else {
    out.line('Notes:');
    for (const note of finding.notes) {
      const run = note.runNumber === null ? '' : `, run ${String(note.runNumber)}`;
      out.line(`    ${by(note.createdBy, note.createdAt)}${note.byAssistant ? ' (assistant)' : ''}${run}`);
      indented(out, '        ', note.body);
    }
  }
}

export function printSimilar(out: Output, similar: Schemas['SimilarToFinding']): void {
  out.line();
  if (similar.issues.length === 0 && similar.findings.length === 0) {
    out.line('Similar: nothing looks like it.');
    return;
  }
  out.line('Similar:');
  for (const issue of similar.issues) {
    out.line(
      `    ${issue.key}  ${asData(issue.title)}  [${asData(issue.statusName)}; ${REASON_WORDS[issue.reason]}]`,
    );
  }
  for (const other of similar.findings) {
    out.line(`    finding ${String(other.number)}  ${asData(other.title)}  [${standing(other)}]`);
  }
}

/** What a save answers: the number the next command names, and what is still missing. */
export function printSaved(out: Output, finding: Finding, verb: string): void {
  fields(out, [
    [verb, `finding ${String(finding.number)} — ${asData(finding.title)}`],
    ['Missing', missing(finding) || 'nothing'],
    ['Files', finding.attachments.map((file) => asData(file.filename)).join(', ') || '(none)'],
    ['Row version', String(finding.rowVersion)],
  ]);
}
