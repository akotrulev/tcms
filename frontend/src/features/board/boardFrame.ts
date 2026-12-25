/**
 * Plan 051: what the Board page adds to the board view it mounts. With no provider the view narrows
 * nothing, a card carries no test mark and its title opens the issue page, which is what a
 * refinement board does.
 */
import { createContext, useContext } from 'react';
import type { BoardIssueCard, ProofIssue } from '../../api/types';

export interface BoardFrame {
  /** Whether the picked stack and the pressed chip leave this card on the board. */
  shows: (card: BoardIssueCard) => boolean;
  /** The stack picked, where the project has more than one. */
  stackId: string | undefined;
  /** How the card's story stands in its open release; undefined while that is not known. */
  proofOf: (issueKey: string) => ProofIssue | undefined;
  /** Whether every open release in view has read: a sum over some of them would pass for all. */
  proofKnown: boolean;
  /** The query string that opens the card's drawer; undefined for a card that has none. */
  drawerFor: (card: BoardIssueCard) => string | undefined;
}

/** Marks a history entry the drawer was opened on, so that closing it goes back to the board. */
export const OPENED_FROM_BOARD = { openedFromBoard: true } as const;

export const BoardFrameContext = createContext<BoardFrame | null>(null);

export function useBoardFrame(): BoardFrame | null {
  return useContext(BoardFrameContext);
}
