/**
 * Plan 048, S2 — what a card of a refinement board says about its proposal, and whether its menu offers
 * to ask for one. A context, as `blockActions.ts` is: a card is drawn three components below the board.
 *
 * Absent (null) on every other board, which therefore shows none of it.
 */
import { createContext, useContext } from 'react';
import type { AiJob, BoardIssueCard } from '../../api/types';
import { AI_JOB_WAITING_LABELS } from '../../lib/labels';

export interface RefinementCards {
  /** The newest `story.refine` job of each issue, by issue key. Empty with AI off. */
  jobOf: ReadonlyMap<string, AiJob>;
  hasKey: boolean;
  /** Opens the ask dialog; null with AI off. */
  ask: ((issueKey: string, opener: HTMLElement | null) => void) | null;
  /** Why this reader may not ask, when they may not. */
  askRefusal: string | undefined;
}

export const RefinementCardsContext = createContext<RefinementCards | null>(null);

export const useRefinementCards = () => useContext(RefinementCardsContext);

export type CardRefinement =
  | { kind: 'PROPOSING' | 'NEEDS_KEY' | 'WAITING'; words: string }
  | { kind: 'TO_REVIEW'; words: string };

/** An open job is said first; otherwise what waits for a decision; otherwise nothing. */
export function cardRefinementOf(
  waiting: number,
  job: AiJob | undefined,
  hasKey: boolean,
): CardRefinement | null {
  if (job?.state === 'QUEUED' || job?.state === 'RUNNING') {
    return { kind: 'PROPOSING', words: 'Proposing' };
  }
  if (job?.state === 'WAITING') {
    if (!hasKey && job.waitingReason === 'NEEDS_A_PERSON') {
      return { kind: 'NEEDS_KEY', words: 'Waiting for a key' };
    }
    return {
      kind: 'WAITING',
      words: job.waitingReason ? AI_JOB_WAITING_LABELS[job.waitingReason] : 'Waiting',
    };
  }
  return waiting > 0 ? { kind: 'TO_REVIEW', words: `${waiting} to review` } : null;
}

export interface AskEntry {
  run: (opener: HTMLElement | null) => void;
  /** Why the entry is disabled. */
  refusal: string | undefined;
}

/** The card menu's **Ask for a proposal**, or none: AI off, another kind of board, or a done issue. */
export function askEntryOf(refinement: RefinementCards | null, card: BoardIssueCard): AskEntry | null {
  const ask = refinement?.ask;
  if (!refinement || !ask || card.status.kind === 'DONE') return null;

  const open = cardRefinementOf(0, refinement.jobOf.get(card.key), refinement.hasKey);
  const jobRefusal =
    open?.kind === 'PROPOSING'
      ? 'Already being proposed'
      : open?.kind === 'NEEDS_KEY'
        ? 'Waiting for a key'
        : undefined;

  return {
    run: (opener) => ask(card.key, opener),
    refusal: refinement.askRefusal ?? jobRefusal,
  };
}
