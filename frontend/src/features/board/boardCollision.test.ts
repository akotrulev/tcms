import type { Collision, CollisionDescriptor, DroppableContainer } from '@dnd-kit/core';
import { describe, expect, it } from 'vitest';
import { groupFirst } from './boardCollision';

type Args = Parameters<typeof groupFirst>[0];

/** A droppable at a rectangle; only `id` and the rect are read by the two rules. */
function world(rects: Record<string, { left: number; top: number; width: number; height: number }>) {
  const droppableRects = new Map(
    Object.entries(rects).map(([id, r]) => [
      id,
      { ...r, right: r.left + r.width, bottom: r.top + r.height },
    ]),
  );
  const droppableContainers = Object.keys(rects).map(
    (id) => ({ id, disabled: false, data: { current: undefined }, node: { current: null }, rect: { current: null } }) as unknown as DroppableContainer,
  );
  return { droppableRects, droppableContainers } as unknown as Pick<Args, 'droppableRects' | 'droppableContainers'>;
}

const cell = { left: 0, top: 0, width: 300, height: 400 };
const groupA = { left: 10, top: 10, width: 280, height: 150 };
const groupB = { left: 10, top: 200, width: 280, height: 150 };
const ids = (hits: Collision[] | CollisionDescriptor[]) => hits.map((hit) => hit.id);

describe('groupFirst — what a drag is over', () => {
  const layout = world({ 'a|release': cell, 'a|release@one': groupA, 'a|release@two': groupB });

  it('ranks a group ahead of its cell for a pointer inside both', () => {
    const hits = groupFirst({
      ...layout,
      active: { id: 'WEB-1' },
      collisionRect: { left: 20, top: 20, width: 50, height: 50, right: 70, bottom: 70 },
      pointerCoordinates: { x: 40, y: 40 },
    } as unknown as Args);
    expect(ids(hits)).toEqual(['a|release@one', 'a|release']);
  });

  it('answers a keyboard drag, which has no pointer, by the card overlapping the target', () => {
    const hits = groupFirst({
      ...layout,
      active: { id: 'WEB-1' },
      collisionRect: { left: 20, top: 210, width: 250, height: 90, right: 270, bottom: 300 },
      pointerCoordinates: null,
    } as unknown as Args);
    expect(ids(hits)[0]).toBe('a|release@two');
    expect(ids(hits)).toContain('a|release');
  });

  it('falls back to the cell when a keyboard drag overlaps no group', () => {
    const hits = groupFirst({
      ...layout,
      active: { id: 'WEB-1' },
      collisionRect: { left: 20, top: 365, width: 250, height: 30, right: 270, bottom: 395 },
      pointerCoordinates: null,
    } as unknown as Args);
    expect(ids(hits)).toEqual(['a|release']);
  });
});
