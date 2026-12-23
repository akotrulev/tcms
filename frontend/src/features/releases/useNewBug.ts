/**
 * Plan 046, S4 — the new bug as the dialog shows it, which is what is sent. Only what was changed is held,
 * so the rest follows the finding. With no fix side the stack offered is the found-in issue's, which no
 * finding member carries.
 */
import { useState } from 'react';
import { useClassification, useIssue, useStacks } from '../../api/queries';
import type { Finding, Priority } from '../../api/types';

export interface BugValues {
  title: string;
  priority: Priority;
  /** Empty is **Not sure**. */
  stackId: string;
  /** Empty is **No area**. */
  areaId: string;
}

export function useNewBug(projectId: string, finding: Finding, shown: boolean) {
  const [edits, setEdits] = useState<Partial<BugValues>>({});
  const readsFoundIn = shown && finding.stackId === null && finding.foundInKey !== null;
  const foundIn = useIssue(readsFoundIn ? (finding.foundInKey ?? '') : '');
  const stacks = useStacks(projectId, { includeArchived: true });
  const lists = useClassification(projectId);

  const values: BugValues = {
    title: edits.title ?? finding.title,
    priority: edits.priority ?? finding.severity,
    stackId: edits.stackId ?? finding.stackId ?? (readsFoundIn ? foundIn.data?.stackId : null) ?? '',
    areaId: edits.areaId ?? finding.areaId ?? '',
  };

  return {
    values,
    edit: <Part extends keyof BugValues>(part: Part, value: BugValues[Part]) =>
      setEdits((current) => ({ ...current, [part]: value })),
    typed: Object.keys(edits).length > 0,
    /** A default still being read is not yet shown, so it cannot be confirmed. */
    pending:
      stacks.isPending
      || lists.isPending
      || (edits.stackId === undefined && readsFoundIn && foundIn.isPending),
    foundIn: readsFoundIn ? foundIn : null,
    stacks,
    lists,
  };
}

export type NewBug = ReturnType<typeof useNewBug>;
