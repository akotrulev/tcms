/**
 * What a column move and a Blocked mark say, in one place — plan 037 T1.
 *
 * Both adapters move a card by COLUMN (`board move`, `move-card`) and both block an issue with a
 * reason, and the three rules that are not obvious live here so the CLI and the MCP server refuse
 * the same mistake with the same sentence:
 *
 *   - a stack on a move means something only when the column is the one holding the `DONE`-role
 *     status (**In release** in the seed), because that is the only drop that joins a release — the
 *     server ignores a `stackId` anywhere else (OQ9), and a flag the server silently ignores is one
 *     a caller believes worked, so the adapter refuses it first (OQ20);
 *   - a move into that column that leaves the card with no stack succeeded, and the server's answer
 *     carries no notice field (OQ2), so the adapter says it — **done is not in a release**;
 *   - a block reason is 1–500 characters, checked before a request is sent (`BlockInput`).
 *
 * Everything here is pure: the adapter reads the board and the stack list and hands the rows over.
 */
import { TcmsClientError } from '../errors.js';
import type { components } from '../schema.js';
import { clearsStack, stackToSet } from './stacks.js';

type BoardColumn = components['schemas']['BoardColumn'];
type Stack = components['schemas']['Stack'];
type CardMoveResult = components['schemas']['CardMoveResult'];
type IssueBlock = components['schemas']['IssueBlock'];

/** `BlockInput.reason`'s bounds, from `openapi.yaml`. */
export const MAX_BLOCK_REASON = 500;

/**
 * Whether dropping a card on this column files it as done — the column whose DEFAULT status is the
 * `DONE` role. A column that merely claims a done status among others files a drop under its
 * default (D2), so the default is what decides.
 */
export function isReleaseColumn(column: BoardColumn): boolean {
  return column.statuses.find((status) => status.id === column.defaultStatusId)?.role === 'DONE';
}

/**
 * The stack a `--stack` / `stack` move names, as `{id, name}`, or a refusal.
 *
 * Refused **before any request** when the column is not the release column (OQ20) and when the
 * name is unknown, archived or `none` — a move cannot clear a stack, and the sentence says what
 * does. `stacks` is the project's list, archived ones included, so an archived name is recognised
 * and refused with the active ones rather than reported as unknown.
 */
export function stackForMove(
  column: BoardColumn,
  stacks: readonly Stack[],
  wanted: string | null,
): { id: string; name: string } {
  if (!isReleaseColumn(column)) {
    throw new TcmsClientError(
      `A stack applies only when the card is dropped on the column that holds the done status, and `
        + `'${column.name}' is not that column. Leave the stack out, or name that column.`,
    );
  }
  if (wanted === null || clearsStack(wanted)) {
    throw new TcmsClientError(
      'A move cannot clear a stack. Name the stack of the release the card joins, or leave the '
        + 'stack out.',
    );
  }
  // Never null: `clearsStack` was handled above.
  return stackToSet(stacks, wanted)!;
}

/**
 * Whether a move ended with the issue done and in no release: its status is the `DONE` role and
 * the server gave it no stack. The server's rule (several or no active stacks, nobody named one)
 * is not reproduced here — the card says what happened, so this reads the answer.
 */
export function movedDoneWithoutRelease(moved: CardMoveResult): boolean {
  return moved.card.status.role === 'DONE'
    && moved.card.stack === null
    && moved.card.releaseVersion === null;
}

/**
 * The sentence for a card that landed done and in no release (OQ2). `how` is the surface's own
 * spelling of the remedy — a command line or a tool call — so the advice can be typed as written.
 */
export function noReleaseSentence(key: string, how: string): string {
  return `${key} is done but in no release: it has no stack, and the project has none or several `
    + `active ones, so nothing was guessed. To put it in a release, name a stack: ${how}`;
}

/** The reason as sent, or a refusal naming the bounds. Trimmed; empty after trimming is refused. */
export function blockReasonOf(value: string | undefined): string {
  const reason = value?.trim() ?? '';
  if (reason === '') {
    throw new TcmsClientError(
      'A block needs a reason, in 1 to 500 characters — a blocker nobody can read cannot be '
        + 'cleared by anyone else.',
    );
  }
  if (reason.length > MAX_BLOCK_REASON) {
    throw new TcmsClientError(
      `The reason is ${String(reason.length)} characters; the most a block takes is `
        + `${String(MAX_BLOCK_REASON)}. Shorten it, and put the detail in a comment.`,
    );
  }
  return reason;
}

/** An issue's Blocked mark as a reader says it — null is not blocked. */
export function blockedSentence(block: IssueBlock | null | undefined): string {
  if (!block) return '(not blocked)';
  const by = block.by ? ` by ${block.by.displayName}` : '';
  return `${block.reason} (since ${block.since.slice(0, 10)}${by})`;
}
