import { useRef, useState } from 'react';
import { ApiError } from '../../api/client';
import { useChangeGrant, useRevokeRole } from '../../api/queries';
import type { Role, Team } from '../../api/types';
import {
  Badge,
  Banner,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeaderCell,
  TableRow,
} from '../../components/kit';
import {
  Button,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { roleLabels } from '../../lib/labels';
import { isManagerRole, subjectName, type PeopleRow } from '../admin/roleAccess';

export interface PeopleList {
  rows: PeopleRow[];
  noManager: boolean;
  /** Ids of the people whose membership of the company is still an invitation. */
  invited: ReadonlySet<string>;
  teams: ReadonlyMap<string, Team>;
  managerRole: Role | undefined;
  memberRole: Role | undefined;
}

export function PeopleTable({
  list,
  canManage,
  projectName,
}: {
  list: PeopleList;
  canManage: boolean;
  projectName: string;
}) {
  return (
    <>
      {list.rows.every((row) => row.origin === 'companyAdmin') && (
        <p className="mt-0 mb-3 text-[12.5px] text-ink-3" data-testid="People.OnlyAdmins">
          Nobody has been added to this project yet.
        </p>
      )}
      <Table data-testid="People.Table">
        <TableHead>
          <TableRow>
            <TableHeaderCell>Name</TableHeaderCell>
            <TableHeaderCell className="w-[120px]">Role</TableHeaderCell>
            <TableHeaderCell className="w-[220px]">From</TableHeaderCell>
            <TableHeaderCell className="w-[110px]">Status</TableHeaderCell>
            {canManage && (
              <TableHeaderCell className="w-[110px]" align="right">
                Actions
              </TableHeaderCell>
            )}
          </TableRow>
        </TableHead>
        <TableBody>
          {list.rows.map((row) => (
            <Person
              key={row.grant.id}
              row={row}
              list={list}
              canManage={canManage}
              projectName={projectName}
            />
          ))}
        </TableBody>
      </Table>
    </>
  );
}

function originLabel({ origin, grant }: PeopleRow): string {
  switch (origin) {
    case 'direct':
      return 'Direct';
    case 'team':
      return `Team ${grant.team?.name ?? ''}`;
    case 'company':
      return 'The company';
    case 'companyAdmin':
      return 'Company Admin';
  }
}

/** A refused write, worded for the row or the dialog that asked. */
function refusal(error: Error): string {
  if (error instanceof ApiError && error.fieldErrors) {
    return Object.values(error.fieldErrors).flat().join(' ');
  }
  return describeError(error).body;
}

function Person({
  row,
  list,
  canManage,
  projectName,
}: {
  row: PeopleRow;
  list: PeopleList;
  canManage: boolean;
  projectName: string;
}) {
  const { grant, origin, replaced } = row;
  const change = useChangeGrant();
  const revoke = useRevokeRole();
  const [confirming, setConfirming] = useState(false);
  const trigger = useRef<HTMLButtonElement>(null);

  const name = subjectName(grant);
  const members = grant.team ? (list.teams.get(grant.team.id)?.members ?? []) : [];
  const failure = change.error ?? revoke.error;
  const busy = change.isPending || revoke.isPending;
  // Rows from the company are changed on the company's screen, where their reach is visible.
  const actionable = origin === 'direct' || origin === 'team';
  // Manager is for people, so a team row offers neither direction.
  const otherRole =
    origin !== 'direct' ? undefined : isManagerRole(grant.role) ? list.memberRole : list.managerRole;

  const changeTo = (role: Role) => {
    revoke.reset();
    change.mutate({ assignmentId: grant.id, change: { roleId: role.id } });
  };

  const remove = () => {
    setConfirming(false);
    change.reset();
    revoke.mutate(grant.id);
  };

  return (
    <TableRow data-testid="People.Table.Row">
      <TableCell
        variant="title"
        subtitle={members.length > 0 ? members.map((member) => member.displayName).join(', ') : undefined}
      >
        {name}
        {failure && (
          <span
            role="alert"
            className="mt-1 block text-[12px] font-normal text-[color:var(--color-failed)]"
            data-testid="People.Table.Row.Error"
          >
            {refusal(failure)}
          </span>
        )}
      </TableCell>
      <TableCell>
        <Badge
          tone="plain"
          className={replaced ? 'line-through' : undefined}
          data-testid="People.Table.Row.Role"
        >
          {roleLabels[grant.role.name]}
        </Badge>
      </TableCell>
      <TableCell className="whitespace-normal">
        <span data-testid="People.Table.Row.From">{originLabel(row)}</span>
        {replaced && (
          <span
            className="ml-1.5"
            title="This project grants them a role of its own, which replaces the company-wide one."
          >
            <Badge tone="skipped" data-testid="People.Table.Row.Replaced">
              replaced here
            </Badge>
          </span>
        )}
      </TableCell>
      <TableCell>
        {grant.user && list.invited.has(grant.user.id) && (
          <Badge tone="plain" data-testid="People.Table.Row.Status">
            Invited
          </Badge>
        )}
      </TableCell>
      {/* The menu's button stays enabled while saving, so the focus returned to it is kept. */}
      {canManage && (
        <TableCell align="right">
          {actionable && (
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button
                  ref={trigger}
                  size="sm"
                  aria-busy={busy}
                  aria-label={`Actions for ${name}`}
                  data-testid="People.RowMenu"
                >
                  {busy ? 'Saving…' : '⋮'}
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end">
                {otherRole && (
                  <DropdownMenuItem
                    disabled={busy}
                    onSelect={() => changeTo(otherRole)}
                    data-testid={
                      isManagerRole(otherRole)
                        ? 'People.RowMenu.MakeManager'
                        : 'People.RowMenu.MakeMember'
                    }
                  >
                    Make {roleLabels[otherRole.name]}
                  </DropdownMenuItem>
                )}
                <DropdownMenuItem
                  disabled={busy}
                  onSelect={() => setConfirming(true)}
                  data-testid="People.RowMenu.Remove"
                >
                  Remove
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          )}
        </TableCell>
      )}

      {confirming && (
        <Dialog open onOpenChange={(next: boolean) => !next && setConfirming(false)}>
          <DialogContent
            className="max-w-md text-left"
            data-testid="People.Remove"
            // The menu that opened this is gone by now, so focus is handed back by hand.
            onCloseAutoFocus={(event) => {
              event.preventDefault();
              trigger.current?.focus();
            }}
          >
            <DialogHeader>
              <DialogTitle>
                Remove {name} from {projectName}?
              </DialogTitle>
            </DialogHeader>
            <div className="mt-4 whitespace-normal">
              <Banner tone="neutral">
                <span>
                  {grant.team
                    ? 'Everybody in this team loses what this grant gave them here, unless another grant also gives it.'
                    : 'They lose access to this project, and so do their assistants, unless a team or the company also gives it.'}
                </span>
              </Banner>
            </div>
            <DialogFooter>
              <Button variant="quiet" onClick={() => setConfirming(false)} data-testid="People.Remove.Cancel">
                Cancel
              </Button>
              <Button variant="danger" onClick={remove} data-testid="People.Remove.Confirm">
                Remove
              </Button>
            </DialogFooter>
          </DialogContent>
        </Dialog>
      )}
    </TableRow>
  );
}
