/**
 * How Home prints — plan 049 T1: what waits on the reader, yours before what is open to anyone, and
 * then what was done.
 *
 * Titles and names are other people's text, so each loses its control characters.
 */
import { type components } from '@tcms/client';

import { asData, show, showDate, table, type Output } from './output.js';

type NeedsYou = components['schemas']['NeedsYou'];
type NeedsYouItem = components['schemas']['NeedsYouItem'];
type HomeActivity = components['schemas']['HomeActivity'];
type DoneItem = components['schemas']['DoneItem'];

const WAITING_WORDS: Record<components['schemas']['NeedsYouKind'], string> = {
  VERDICT_FAILED: 'verdict failed',
  RETEST: 're-test',
  RUN_CHECK: 'run outcome to check',
  RUN_ASSUMPTION: 'run assumption to confirm',
  FINDING: 'open finding',
  FINDING_QUESTION: 'open question',
  AREA_UNOWNED: 'area without an owner',
  CLOSE_BLOCKED: 'release cannot close',
  ISSUE_BLOCKED: 'blocked',
  MERGE_WAITING: 'merge waiting',
  AREA_PROPOSED: 'proposed area',
  REFINEMENT_ITEMS: 'refinement to review',
  REFINEMENT_QUESTION: 'refinement question',
  CASE_REVIEW: 'cases to review',
  CASE_PROPOSAL: 'case proposals',
  REVIEW_REQUESTED: 'review asked',
  AI_WAITING: 'AI waiting',
  AI_FAILED: 'AI failed',
};

const REASON_WORDS: Record<components['schemas']['AiJobWaitingReason'], string> = {
  NEEDS_A_PERSON: 'needs a person',
  NO_SERVER_AGENT: 'no server agent',
  SERVER_AGENT_OFF: 'server agent off',
  KEY_REFUSED: 'key refused',
  BUDGET_SPENT: 'budget spent',
};

const DONE_WORDS: Record<components['schemas']['DoneKind'], string> = {
  ISSUE_DONE: 'issue done',
  RELEASE_CUT: 'release cut',
  RELEASE_CLOSED: 'release closed',
  RUNBOOK_RUN: 'runbook run',
  TEST_RUN: 'test run',
  FINDING_LOGGED: 'finding logged',
};

/** A person is named alone; anything else says what it was, after the user behind it if there is one. */
const ACTOR_WORDS: Record<components['schemas']['HomeActorKind'], string | null> = {
  PERSON: null,
  ASSISTANT: 'assistant',
  SERVER_AGENT: 'server agent',
  PULL_REQUEST: 'pull request',
  CI: 'CI',
};

function waitingWords(item: NeedsYouItem): string {
  const reason = item.waitingReason === null ? '' : `: ${REASON_WORDS[item.waitingReason]}`;
  const count = item.count > 1 ? ` (${String(item.count)})` : '';
  return `${WAITING_WORDS[item.kind]}${reason}${count}`;
}

function who(by: DoneItem['by']): string {
  const name = by.user === null ? null : asData(by.user.displayName);
  const kind = ACTOR_WORDS[by.kind];
  if (kind === null) return show(name);
  return name === null ? kind : `${name} (${kind})`;
}

function printWaiting(out: Output, heading: string, items: readonly NeedsYouItem[]): void {
  out.line(`${heading} (${String(items.length)}):`);
  table(out, items, [
    { header: 'SINCE', value: (row) => showDate(row.since) },
    { header: 'PROJECT', value: (row) => asData(row.projectKey) },
    { header: 'WHAT', value: waitingWords },
    { header: 'KEY', value: (row) => (row.issueKey === null ? '—' : asData(row.issueKey)) },
    { header: 'TITLE', value: (row) => asData(row.title) },
  ]);
}

export function printHome(out: Output, needsYou: NeedsYou, activity: HomeActivity): void {
  printWaiting(out, 'Waiting on you', needsYou.items.filter((item) => item.owner === 'YOU'));
  out.line();
  printWaiting(out, 'Open to anyone', needsYou.items.filter((item) => item.owner === 'ANYONE'));
  if (needsYou.total > needsYou.items.length) {
    out.line(`Only the ${String(needsYou.items.length)} oldest of ${String(needsYou.total)} waiting items are listed.`);
  }

  out.line();
  out.line(`Done since ${showDate(activity.from)} UTC (${String(activity.doneTotal)}):`);
  table(out, activity.done, [
    { header: 'WHEN', value: (row) => showDate(row.at) },
    { header: 'PROJECT', value: (row) => asData(row.projectKey) },
    { header: 'WHAT', value: (row) => `${DONE_WORDS[row.kind]}${row.withAi ? ', with AI' : ''}` },
    { header: 'BY', value: (row) => who(row.by) },
    { header: 'KEY', value: (row) => (row.issueKey === null ? '—' : asData(row.issueKey)) },
    { header: 'TITLE', value: (row) => asData(row.title) },
  ]);
  if (activity.doneTotal > activity.done.length) {
    out.line(`Only the ${String(activity.done.length)} newest of ${String(activity.doneTotal)} are listed.`);
  }
}
