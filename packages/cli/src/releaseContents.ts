/**
 * How a release's contents and a cut's preview print — plan 041 T1.
 *
 * Shared by `release show` (a read) and `release cut` (a write), so the list a Manager confirms is
 * laid out as the list testers then read. Rendering only; the grouping is `@tcms/client`'s.
 */
import {
  currentVerdict,
  groupContents,
  mergeWaitingCell,
  releaseAreaAt,
  type components,
} from '@tcms/client';

import { whereItStands } from './needs.js';
import { asData, show, showDate, type Output } from './output.js';

type Contents = components['schemas']['ReleaseContents'];
type ReleaseIssue = components['schemas']['ReleaseIssue'];

export const STATE_WORDS = {
  TO_TEST: 'to test',
  PASSED: 'passed',
  FAILED: 'failed',
  RETEST: 'ready to re-test',
  NOT_TESTED: 'not tested',
} satisfies Record<components['schemas']['IssueTestState'], string>;

export const AREA_STATE_WORDS = {
  TO_DO: 'to do',
  IN_TEST: 'in test',
  TESTED: 'tested',
} satisfies Record<components['schemas']['AreaTestState'], string>;

export const RESULT_WORDS = {
  PASS: 'passed',
  FAIL: 'failed',
  NOT_TESTED: 'not tested',
  CLEARED: 'cleared',
} satisfies Record<components['schemas']['TestVerdictResult'], string>;

export const SURFACE_WORDS = {
  SCREEN: 'screen',
  API_ONLY: 'API only',
  EVIDENCE: 'evidence',
} satisfies Record<components['schemas']['CheckedSurface'], string>;

/** A note in a list is a reminder; `--json` has the whole of it. */
const NOTE_LIMIT = 200;

/** `To test 3, …` of the whole release, as the page's header counts them. */
export function testingCounts(testing: components['schemas']['ReleaseTesting']): string {
  return [
    `${String(testing.toTest)} to test`,
    `${String(testing.passed)} passed`,
    `${String(testing.failed)} failed`,
    `${String(testing.retest)} ready to re-test`,
    `${String(testing.notTested)} not tested`,
  ].join(', ');
}

/** Where an issue's testing stands, then the verdict it has now and its note. */
function printTesting(out: Output, issue: ReleaseIssue): void {
  const verdict = currentVerdict(issue);
  const line = [`Test: ${STATE_WORDS[issue.testState]}`];
  if (verdict) {
    const surface = verdict.checked ? ` (${SURFACE_WORDS[verdict.checked]})` : '';
    const files = verdict.fileCount > 0
      ? `, ${String(verdict.fileCount)} file${verdict.fileCount === 1 ? '' : 's'}`
      : '';
    line.push(
      `verdict: ${RESULT_WORDS[verdict.result]}${surface} by ${asData(verdict.recordedBy.displayName)}, `
        + `${showDate(verdict.recordedAt)}${files}`,
    );
  }
  if (issue.mergeWaiting) line.push(mergeWaitingCell(issue.mergeWaiting));
  out.line(`        ${line.join(' — ')}`);

  if (verdict?.note) {
    const note = asData(verdict.note);
    out.line(`        Note: ${note.length > NOTE_LIMIT ? `${note.slice(0, NOTE_LIMIT)}…` : note}`);
  }
}

const count = (n: number) => `${String(n)} issue${n === 1 ? '' : 's'}`;

/**
 * Audience, then area and part, then the issues with their summaries and a story's tasks under it.
 *
 * `areas: false` leaves out part and owner, for an open release, which has no release areas yet.
 * `needs: false` leaves out what each issue needs, for a cut's preview, which warns of those itself.
 * `testing: true` adds each area's and issue's test state, for a release that has been cut.
 */
export function printContents(
  out: Output,
  contents: Contents,
  { areas, needs, testing }: { areas: boolean; needs: boolean; testing: boolean },
): void {
  if (contents.issues.length === 0) {
    out.line('No issues.');
    return;
  }

  for (const audience of groupContents(contents)) {
    out.line(`${audience.audience ?? 'No audience'} — ${count(audience.issueCount)}`);
    for (const group of audience.groups) {
      const heading = [group.area ?? 'No area'];
      if (areas) {
        if (group.parts > 1) heading.push(`part ${String(group.part)} of ${String(group.parts)}`);
        if (group.name !== null) heading.push(group.name);
        heading.push(group.owner ? `owner ${group.owner.displayName}` : 'no owner');
      }
      // After the count, so the heading reads the same with or without it.
      const row = testing ? releaseAreaAt(contents, group.areaId, group.part) : undefined;
      const state = row ? ` · ${AREA_STATE_WORDS[row.testState]}` : '';
      out.line(`  ${heading.join(' · ')} — ${count(group.issues.length)}${state}`);
      for (const issue of group.issues) printIssue(out, issue, { needs, testing });
    }
  }
}

/** `Needs ACME-125 — in Backend 2.5 — behind`, one line for each. */
function printNeedMarks(out: Output, indent: string, links: ReleaseIssue['needs']): void {
  for (const link of links) {
    out.line(`${indent}Needs ${link.key} — ${whereItStands(link)}${link.behind ? ' — behind' : ''}`);
  }
}

function printIssue(
  out: Output,
  issue: ReleaseIssue,
  { needs, testing }: { needs: boolean; testing: boolean },
): void {
  // A story is must-test by its own mark or by a task's.
  const mustTest = issue.mustTest || issue.tasks.some((task) => task.mustTest);
  const marks = [
    ...(testing && mustTest ? ['must-test'] : []),
    ...(issue.assignee ? [`assignee ${issue.assignee.displayName}`] : []),
    ...(issue.suggested.length > 0 ? [`suggested: ${issue.suggested.join(', ').toLowerCase()}`] : []),
    ...(issue.proposedArea !== null ? [`proposed area: ${issue.proposedArea}`] : []),
    ...(issue.sortingPending ? ['waiting to be sorted'] : []),
  ];
  const tail = marks.length > 0 ? `  (${marks.join('; ')})` : '';
  out.line(`    ${issue.key}  ${issue.type.name}  ${issue.title}${tail}`);
  if (issue.summary !== null) out.line(`        ${issue.summary}`);
  if (testing) printTesting(out, issue);
  if (needs) printNeedMarks(out, '        ', issue.needs);
  for (const task of issue.tasks) {
    out.line(`        ${task.key}  ${task.type.name}  ${task.title}`);
    if (needs) printNeedMarks(out, '            ', task.needs);
  }
}

/**
 * Everything a Manager reads before confirming: what goes, what stays behind and what needs a look.
 * Nothing missing blocks a cut (spec AC5), so the counts name the issues and stop there.
 */
export function printCutPreview(
  out: Output,
  preview: components['schemas']['CutPreview'],
  { heldBack, nextVersion, nextDate }: {
    heldBack: readonly string[];
    nextVersion: string | null;
    nextDate: string | null;
  },
): void {
  const { contents } = preview;
  const held = new Set(heldBack);
  const going = contents.issues.filter((issue) => !held.has(issue.key));
  // An id the answer does not name counts as none, as `groupContents` lists it.
  const areaNames = new Map(contents.areas.map((area) => [area.id, area.name]));
  const audienceIds = new Set(contents.audiences.map((audience) => audience.id));
  const areaOf = (issue: ReleaseIssue) =>
    (issue.areaId !== null && areaNames.has(issue.areaId) ? issue.areaId : null);

  out.line(
    `Cut ${contents.stackName} ${contents.version} → next release ${nextVersion ?? preview.nextVersion}`
      + (nextDate === null ? '' : `, target date ${nextDate}`),
  );
  if (preview.inTesting.length > 0) {
    out.line(`Still in testing: ${preview.inTesting.map((row) => row.version).join(', ')}`);
  }

  if (preview.waiting.length > 0) {
    out.line();
    out.line(`Waiting outside this release (tcms issue edit KEY --stack ${contents.stackName} --release in adds one):`);
    for (const row of preview.waiting) {
      out.line(`  ${show(row.key)}  ${show(row.title)} — ${mergeWaitingCell(row.reason)}`);
    }
  }

  const needsALook = ([
    ['No area', (issue) => areaOf(issue) === null],
    ['No audience', (issue) => issue.audienceId === null || !audienceIds.has(issue.audienceId)],
    ['Unconfirmed values', (issue) => issue.suggested.length > 0],
    ['Proposed area', (issue) => issue.proposedArea !== null],
    ['Waiting to be sorted', (issue) => issue.sortingPending],
  ] satisfies [string, (issue: ReleaseIssue) => boolean][])
    .map(([label, test]) => ({ label, keys: going.filter(test).map((issue) => issue.key) }))
    .filter((row) => row.keys.length > 0);
  if (needsALook.length > 0) {
    out.line();
    out.line('Needs a look (none of these stops the cut):');
    for (const row of needsALook) {
      out.line(`  ${row.label}: ${String(row.keys.length)} — ${row.keys.join(', ')}`);
    }
  }

  out.line();
  out.line('Going to testing:');
  printContents(out, { ...contents, issues: going }, { areas: false, needs: false, testing: false });

  // The server's split keeps one story or epic together, so how many parts is its answer, not ours.
  const limit = contents.areaLimit;
  if (limit !== null) {
    for (const area of [...contents.areas, { id: null, name: 'No area' }]) {
      const size = going.filter((issue) => areaOf(issue) === area.id).length;
      if (size > limit) {
        out.line(`${area.name} has ${count(size)}, over the limit of ${String(limit)}: it will be split into parts.`);
      }
    }
  }

  out.line();
  out.line(
    `${String(going.length)} go to testing, ${String(held.size)} held back`
      + (held.size > 0 ? ` (${heldBack.join(', ')})` : '')
      + `, ${String(preview.targetingCount)} move to the next release`,
  );
}
