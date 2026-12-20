import { ApiError } from '../api/client';
import { describeError } from './describeError';

/**
 * The sentence a refused stack write shows.
 *
 * A `409` or `422` carries the conflicting name, version or count in its `detail` (the contract's
 * validation section), which is strictly more useful than `describeError`'s generic conflict copy,
 * so a refusal reads from `detail` and everything else falls through to the shared words.
 */
export function refusalText(error: unknown): string {
  if (error instanceof ApiError && (error.status === 409 || error.status === 422)) {
    return error.detail;
  }
  return describeError(error).body;
}
