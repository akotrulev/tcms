import { pointerWithin, rectIntersection, type CollisionDetection } from '@dnd-kit/core';

/**
 * What a drag is over, on the project board: `pointerWithin` for a pointer, and **`rectIntersection`
 * for the keyboard**, with a release group ranked ahead of the column cell that holds it.
 *
 * `pointerWithin` answers nothing without a pointer (`pointerCoordinates` is null when the drag was
 * started from a key), so a drag lifted with Space and stepped with the arrows ended over nothing
 * and the drop was a no-op — AC5's keyboard move did not move anything (found by 037 G1's walk in a
 * browser; jsdom has no layout, so no test could have). The card the keyboard carries is where the
 * arrows put it, so the rule for it is "the card overlaps it", most overlap first.
 */
export const groupFirst: CollisionDetection = (args) =>
  (args.pointerCoordinates ? pointerWithin(args) : rectIntersection(args)).sort(
    (a, b) => Number(String(b.id).includes('@')) - Number(String(a.id).includes('@')),
  );
