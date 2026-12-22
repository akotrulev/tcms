/**
 * An area or an audience by the name a person types — plan 040 T1.
 *
 * Both are values of the project's classification and both are UUIDs on the wire, so both adapters
 * take the NAME and resolve it here: the CLI's `issue create`/`issue edit` and the MCP's
 * `tcms_write_issue` must refuse the same mistake with the same sentence.
 */
import { TcmsClientError } from '../errors.js';
import type { components } from '../schema.js';

type Dimension = components['schemas']['ClassificationDimension'];

/** The classification list an issue field is read from. */
export type SortingList = 'area' | 'audience';

/**
 * The id to send for `wanted`, or `null` to clear the field.
 *
 * A path (`Payments.Refunds`) wins over a name, and a name two values share is refused with their
 * paths rather than guessed. `none` clears, as it does for a stack, unless the list has a value of
 * that name.
 */
export function sortingValueToSet(
  classification: readonly Dimension[],
  list: SortingList,
  wanted: string | null,
): string | null {
  if (wanted === null) return null;

  const values = classification.find((dimension) => dimension.key === list)?.values ?? [];
  const word = wanted.trim().toLowerCase();
  const byPath = values.filter((value) => value.path.toLowerCase() === word);
  const found = byPath.length > 0 ? byPath : values.filter((value) => value.name.toLowerCase() === word);

  if (found.length === 1) return found[0]!.id;
  if (found.length > 1) {
    throw new TcmsClientError(
      `More than one ${list} is called '${wanted}'. Name one by its path: `
        + `${found.map((value) => value.path).join(', ')}.`,
    );
  }
  if (word === 'none') return null;

  throw new TcmsClientError(
    `No ${list} '${wanted}' in this project. It has: `
      + `${values.map((value) => value.name).join(', ') || '(none)'}.`,
  );
}
