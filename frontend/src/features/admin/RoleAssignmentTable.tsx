import { useState } from 'react';
import { ApiError } from '../../api/client';
import { useRevokeRole } from '../../api/queries';
import type { RoleAssignment } from '../../api/types';
import { PermissionGate } from '../../components/PermissionGate';
import {
  Badge,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { EM_DASH, formatDateTime } from '../../lib/format';
import { roleLabels } from '../../lib/labels';

/**
 * One grant per row, with its Revoke — the company screen's list.
 *
 * The list is what the caller may **read**, which is wider than what they may revoke (034 D17), so
 * the gate is asked row by row: `project:members` for a row naming a project, `company:members` for
 * one that does not. Two refusals no gate can predict are shown on the row that drew them: a
 * project's only Manager, and the grant carrying the caller's own ability to revoke.
 */
export function RoleAssignmentTable({
  rows,
  testId,
}: {
  rows: readonly RoleAssignment[];
  testId: string;
}) {
  const revoke = useRevokeRole();
  /*
    Keyed by assignment id rather than held as one string. The self-lockout refusal belongs to the
    row that caused it — a single `error` would move the message onto whichever row was clicked
    next, which is how a warning about YOUR grant ends up under somebody else's name.
  */
  const [rowErrors, setRowErrors] = useState<Record<string, string>>({});

  const onRevoke = async (assignment: RoleAssignment) => {
    setRowErrors((current) => ({ ...current, [assignment.id]: '' }));
    try {
      await revoke.mutateAsync(assignment.id);
    } catch (error) {
      // The one refusal `PermissionGate` cannot predict: "you may not revoke the grant carrying
      // your own ability to revoke" is a fact about the ROW, not about the caller's permissions,
      // so it can only be surfaced where it happens.
      const message =
        error instanceof ApiError && error.fieldErrors?.assignmentId
          ? error.fieldErrors.assignmentId.join(' ')
          : describeError(error).body;
      setRowErrors((current) => ({ ...current, [assignment.id]: message }));
    }
  };

  return (
    <Table data-testid={`${testId}.Grid`}>
      <TableHead>
        <TableRow>
          <TableHeaderCell>Who</TableHeaderCell>
          <TableHeaderCell className="w-[140px]">Role</TableHeaderCell>
          <TableHeaderCell className="w-[180px]">Project</TableHeaderCell>
          <TableHeaderCell className="w-[160px]">Granted via</TableHeaderCell>
          <TableHeaderCell className="w-[150px]">Granted</TableHeaderCell>
          <TableHeaderCell className="w-[130px]" align="right">
            {/* Header intentionally blank-labelled: the column holds one action per row. */}
            Access
          </TableHeaderCell>
        </TableRow>
      </TableHead>
      <TableBody>
        {[...rows]
          // `projectName` is null for a system-scoped role (an Admin holds it instance-wide,
          // not on a project), so those sort first under an explicit label rather than
          // crashing the comparator or drifting to the bottom unexplained.
          .sort(
            (a, b) =>
              (a.projectName ?? '').localeCompare(b.projectName ?? '') ||
              (a.user?.displayName ?? '').localeCompare(b.user?.displayName ?? ''),
          )
          .map((assignment) => (
            <TableRow key={assignment.id} data-testid={`${testId}.Row`}>
              <TableCell variant="title">{assignment.user?.displayName ?? EM_DASH}</TableCell>
              <TableCell>
                <Badge tone="plain">{roleLabels[assignment.role.name]}</Badge>
              </TableCell>
              <TableCell>
                {assignment.projectName ?? (
                  <span
                    className="text-ink-4"
                    title={
                      assignment.role.scope === 'PROJECT'
                        ? 'Held on every project in the company, unless a project grants this person something else.'
                        : 'A company-scoped role applies across every project.'
                    }
                  >
                    {assignment.role.scope === 'PROJECT' ? 'Every project' : 'Company-wide'}
                  </span>
                )}
              </TableCell>
              <TableCell className="text-[11.5px] text-ink-4">
                {/* Whether a role came through a team or directly determines how you revoke
                    it — removing a person from a project won't help if the team grants it. */}
                {assignment.team ? `${assignment.team.name} (team)` : 'granted directly'}
              </TableCell>
              <TableCell className="text-[11.5px] text-ink-4">
                {formatDateTime(assignment.grantedAt)}
                {/*
                  Beside the date: the two are one answer to "how did this person come to hold
                  this". Null is ordinary — provisioning writes grants with no person behind them —
                  and renders as nothing rather than as "unknown".
                */}
                {assignment.grantedBy && (
                  <span className="block" data-testid={`${testId}.Row.GrantedBy`}>
                    by {assignment.grantedBy.displayName}
                  </span>
                )}
                {rowErrors[assignment.id] && (
                  <span
                    role="alert"
                    className="mt-1 block text-[11px] text-[color:var(--color-failed)]"
                    data-testid={`${testId}.Row.Error`}
                  >
                    {rowErrors[assignment.id]}
                  </span>
                )}
              </TableCell>
              <TableCell align="right">
                <PermissionGate
                  projectId={assignment.projectId ?? 'company'}
                  permission={assignment.projectId ? 'project:members' : 'company:members'}
                >
                  {({ allowed }) => (
                    <Button
                      size="sm"
                      variant="danger"
                      disabled={!allowed || revoke.isPending}
                      onClick={() => void onRevoke(assignment)}
                      data-testid={`${testId}.Row.Revoke`}
                    >
                      Revoke
                    </Button>
                  )}
                </PermissionGate>
              </TableCell>
            </TableRow>
          ))}
      </TableBody>
    </Table>
  );
}
