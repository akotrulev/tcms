/**
 * Plan 051: the Board's five chips, as filters over the cards and the release's proof, with their
 * counts. Nothing here reads or renders.
 */
import type { BoardIssueCard, BoardLane, ProofIssue } from '../../api/types';
import { casesToRun } from '../runs/useStartTesting';

export type BoardChip = 'mine' | 'to-test' | 'failing' | 'blocked' | 'no-case';

/** In the order they are drawn. `needsProof` is what cannot be answered until the proof is read. */
export const BOARD_CHIPS = [
  { id: 'mine', label: 'Mine', testId: 'Mine', needsProof: false },
  { id: 'to-test', label: 'Ready to test', testId: 'ToTest', needsProof: true },
  { id: 'failing', label: 'Failing', testId: 'Failing', needsProof: true },
  { id: 'blocked', label: 'Blocked', testId: 'Blocked', needsProof: false },
  { id: 'no-case', label: 'No test case', testId: 'NoCase', needsProof: true },
] as const satisfies readonly {
  id: BoardChip;
  label: string;
  testId: string;
  needsProof: boolean;
}[];

export function asBoardChip(value: string | null): BoardChip | undefined {
  return BOARD_CHIPS.find((chip) => chip.id === value)?.id;
}

/** A built story with cases still to run. */
export function isReadyToTest(issue: ProofIssue): boolean {
  return issue.proof === 'TO_TEST' && issue.releaseState === 'IN' && casesToRun(issue).length > 0;
}

export interface ChipFacts {
  proofOf: (issueKey: string) => ProofIssue | undefined;
  userId: string | undefined;
}

export function matchesChip(chip: BoardChip, card: BoardIssueCard, facts: ChipFacts): boolean {
  if (chip === 'mine') return facts.userId !== undefined && card.assignee?.id === facts.userId;
  if (chip === 'blocked') return Boolean(card.blocked);

  const issue = facts.proofOf(card.key);
  if (!issue) return false;
  if (chip === 'to-test') return isReadyToTest(issue);
  return issue.proof === (chip === 'failing' ? 'FAILING' : 'NO_CASES');
}

/**
 * The cards still to test whose story is not in the release. The Ship room counts them as still to
 * test and the Ready to test chip does not, so the Board names them beside it (AC19).
 */
export function toTestNotBuilt(
  cards: readonly BoardIssueCard[],
  facts: ChipFacts,
): BoardIssueCard[] {
  return cards.filter((card) => {
    const issue = facts.proofOf(card.key);
    return issue?.proof === 'TO_TEST' && issue.releaseState !== 'IN';
  });
}

export function chipCounts(
  cards: readonly BoardIssueCard[],
  facts: ChipFacts,
): Record<BoardChip, number> {
  const count = (chip: BoardChip) => cards.filter((card) => matchesChip(chip, card, facts)).length;
  return {
    mine: count('mine'),
    'to-test': count('to-test'),
    failing: count('failing'),
    blocked: count('blocked'),
    'no-case': count('no-case'),
  };
}

/** Every card the board holds, once each: a label swimlane can file one card in two lanes. */
export function cardsOf(lanes: readonly BoardLane[]): Map<string, BoardIssueCard> {
  return new Map(lanes.flatMap((lane) => lane.cards.map((card) => [card.key, card] as const)));
}

/** A card's stack; a sub-task with none of its own goes with its story. */
export function stackOf(
  card: BoardIssueCard,
  cards: ReadonlyMap<string, BoardIssueCard>,
): string | undefined {
  if (card.stack) return card.stack.id;
  if (card.typeLevel !== 'TASK' || !card.parentKey) return undefined;
  return cards.get(card.parentKey)?.stack?.id;
}
