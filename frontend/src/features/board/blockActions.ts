import { createContext, useContext } from 'react';

/**
 * What a card's menu does for **Block…** and **Unblock** (037, S4).
 *
 * A context rather than two props because the menu is five components below the board
 * (`ProjectBoardView` → `Swimlane` → `LaneCell` → … → `BoardCardFace` → `MoveToMenu`) and the board
 * owns the one dialog and the one unblock write; threading the pair through every layer in between
 * would put two props on files that never read them. Without a provider (the drag overlay's copy,
 * the composite board) the menu has neither entry.
 */
export interface BlockActions {
  block: (issueKey: string) => void;
  unblock: (issueKey: string) => void;
}

export const BlockActionsContext = createContext<BlockActions | null>(null);

export function useBlockActions(): BlockActions | null {
  return useContext(BlockActionsContext);
}
