/**
 * How an issue's refinement prints — plan 048 T1.
 *
 * Titles, summaries, questions and descriptions are other people's text, or an assistant's. Each loses
 * its control characters, and a description keeps its lines indented under its item, so none of it can
 * pose as the next item or drive the terminal.
 */
import { type components } from '@tcms/client';

import { asBlock, asData, showDate, type Output } from './output.js';

type Refinement = components['schemas']['Refinement'];
type RefinementItem = components['schemas']['RefinementItem'];
type RefinementRound = components['schemas']['RefinementRound'];

const BLOCKER_WORDS: Record<components['schemas']['RefinementBlocker'], string> = {
  NOT_REFINABLE: 'issues of its type are not refined',
  DONE: 'it is done',
  RELEASE_FROZEN: 'it is in a release that is cut or closed',
};

function indented(out: Output, indent: string, text: string): void {
  for (const line of asBlock(text).split('\n')) out.line(line === '' ? '' : `${indent}${line}`);
}

export function printRefinement(out: Output, key: string, refinement: Refinement): void {
  out.line(`Refinement of ${asData(key)}`);
  if (refinement.blockedBy !== null) {
    out.line(`Cannot be refined: ${BLOCKER_WORDS[refinement.blockedBy]}.`);
    if (refinement.waiting.length > 0) out.line('What waits can still be rejected, in the web app.');
  }

  if (refinement.latest === null) {
    out.line('Nothing has been proposed for this issue.');
    return;
  }
  printRound(out, refinement.latest);

  out.line();
  if (refinement.waiting.length === 0) {
    out.line('Nothing waits for review.');
  } else {
    out.line(`Waiting for review (${String(refinement.waiting.length)}):`);
    refinement.waiting.forEach((item, index) => printItem(out, index + 1, item));
  }

  if (refinement.latest.questions.length > 0) {
    out.line();
    out.line('Questions:');
    refinement.latest.questions.forEach((question, index) => {
      out.line(`  ${String(index + 1)}. ${asData(question)}`);
    });
  }

  out.line();
  out.line(
    `Decided: ${String(refinement.acceptedCount)} accepted, ${String(refinement.rejectedCount)} rejected`,
  );
  if (refinement.rejected.length > 0) {
    out.line('Rejected:');
    for (const title of refinement.rejected) out.line(`  - ${asData(title)}`);
  }
}

function printRound(out: Output, round: RefinementRound): void {
  const who = round.createdBy === null ? '' : ` by ${asData(round.createdBy.displayName)}`;
  const how = round.byAssistant ? ', with an API token' : '';
  out.line(`Round ${String(round.round)}, filed ${showDate(round.createdAt)}${who}${how}`);
  if (round.summary !== null) indented(out, '  ', round.summary);
}

/** A criterion is its text; a proposed issue also has a type, a stack, criteria and needs. */
function printItem(out: Output, number: number, item: RefinementItem): void {
  const kind = item.kind === 'CRITERION' ? 'Criterion' : asData(item.type?.name ?? 'Issue');
  const stack = item.stack === null ? '' : ` [${asData(item.stack.name)}]`;
  out.line(`  ${String(number)}. ${kind}: ${asData(item.title)}${stack}`);
  if (item.description !== null) indented(out, '       ', item.description);
  if (item.criteria.length > 0) {
    out.line('     Criteria:');
    for (const criterion of item.criteria) out.line(`       - ${asData(criterion)}`);
  }
  for (const need of item.needs) {
    // An existing child is named by its key; another proposed issue has none yet, only its title.
    const key = need.issueKey === null ? '' : `${asData(need.issueKey)} `;
    out.line(`     Needs: ${key}${asData(need.title)}`);
  }
}
