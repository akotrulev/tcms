/**
 * Plan 051: which sprint the reader is looking at. The sprint is a stack's open release, and the
 * stack is chosen by `?stack=`, so a screen's address says which one.
 */
import { useSearchParams } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import { useStacks } from '../../api/queries';
import type { Stack } from '../../api/types';

export interface Sprint {
  /** The stacks read, for a `DataRegion`: loading, failed with a retry, or loaded. */
  state: UseQueryResult<Stack[]>;
  /** The project's active stacks in position order; empty until read. */
  stacks: Stack[];
  /** Undefined until read, with no stack, or with all stacks shown. */
  stack: Stack | undefined;
  /** The stack's open release. */
  release: NonNullable<Stack['openRelease']> | undefined;
  /** True where no `?stack=` means all of them. */
  allStacks: boolean;
  /** Writes `?stack=`; undefined removes it. */
  selectStack: (stackId: string | undefined) => void;
}

/**
 * A project with one stack is always on it. With several, `?stack=` picks one; without it, or with a
 * stack that is not there, it is the first one, or none when `allStacks` is set (the Board).
 */
export function useSprint(projectId: string, options: { allStacks?: boolean } = {}): Sprint {
  const allStacks = options.allStacks ?? false;
  const state = useStacks(projectId);
  const [params, setParams] = useSearchParams();

  const stacks = Array.isArray(state.data) ? state.data : [];
  const fallback = allStacks && stacks.length > 1 ? undefined : stacks[0];
  const stack = stacks.find((row) => row.id === params.get('stack')) ?? fallback;

  const selectStack = (stackId: string | undefined) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (stackId) next.set('stack', stackId);
        else next.delete('stack');
        return next;
      },
      { replace: true },
    );

  return {
    state,
    stacks,
    stack,
    release: stack?.openRelease ?? undefined,
    allStacks,
    selectStack,
  };
}
