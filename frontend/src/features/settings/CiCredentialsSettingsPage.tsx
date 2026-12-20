import { useState } from 'react';
import { useParams } from 'react-router-dom';
import { useProject, useProjectCiCredentials, useRevokeCiCredential, useUsers } from '../../api/queries';
import type { CiCredential } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion, GridSkeleton } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PageHeader } from '../../components/PageHeader';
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
} from '../../components/ui';
import { tokenState } from '../../lib/apiTokens';
import { describeError } from '../../lib/describeError';
import { EM_DASH, formatDateTime } from '../../lib/format';
import { disabledReason } from '../../lib/permissions';
import { CreateCiCredentialDialog } from './CreateCiCredentialDialog';
import { SettingsSubnav } from './SettingsSubnav';
import { useReturnFocus } from './useReturnFocus';

const WHAT_IT_CAN_DO =
  'A CI credential lets a pipeline read this project’s cases, issues and board, start runs, send '
  + 'results and evidence, add test cases, and create, edit, move and comment on issues. It cannot '
  + 'delete an issue, edit or delete a case, read reports, or do anything only a Manager can.';

/**
 * This project's CI credentials, for its Managers (034 S4).
 *
 * The read costs `project:members` and is refused rather than narrowed, so it is not made at all
 * for a caller without the key.
 */
export function CiCredentialsSettingsPage() {
  const { projectId = '' } = useParams();
  const [creating, setCreating] = useState(false);
  const [revoking, setRevoking] = useState<CiCredential | null>(null);
  const project = useProject(projectId);
  const gate = useCan(projectId);
  const canManage = gate.can('project:members');
  const credentials = useProjectCiCredentials(projectId, canManage);
  // Only to name who created each one; the list does not wait for it.
  const users = useUsers();
  const names = new Map((users.data ?? []).map((user) => [user.id, user.displayName]));

  return (
    <div>
      <PageHeader
        views={<SettingsSubnav projectId={projectId} />}
        testId="CiCredentials.Header"
        title="CI credentials"
        documentTitle={
          project.data ? `CI credentials · ${project.data.name}` : 'CI credentials'
        }
        subtitle="What this project’s pipelines sign in with."
        actions={
          canManage && (
            <Button
              variant="primary"
              onClick={() => setCreating(true)}
              data-testid="CiCredentials.CreateButton"
            >
              Create credential
            </Button>
          )
        }
      />

      {creating && (
        <CreateCiCredentialDialog projectId={projectId} onClose={() => setCreating(false)} />
      )}
      {revoking && (
        <RevokeCiCredentialDialog
          projectId={projectId}
          credential={revoking}
          onClose={() => setRevoking(null)}
        />
      )}

      {!gate.pending && !canManage ? (
        <div data-testid="CiCredentials.Refused">
          <Banner tone="warn">
            <span>{disabledReason('project:members')}</span>
          </Banner>
        </div>
      ) : (
        <DataRegion
          testId="CiCredentials.List"
          state={{ ...credentials, refetch: () => void credentials.refetch() }}
          skeleton={<GridSkeleton rows={4} />}
          isEmpty={(rows) => rows.length === 0}
          empty={{ kind: 'no-records', title: 'No CI credentials', body: WHAT_IT_CAN_DO }}
        >
          {(rows) => (
            <Table data-testid="CiCredentials.Table">
              <TableHead>
                <TableRow>
                  <TableHeaderCell>Name</TableHeaderCell>
                  <TableHeaderCell>Created by</TableHeaderCell>
                  <TableHeaderCell className="w-[150px]">Created</TableHeaderCell>
                  <TableHeaderCell className="w-[150px]">Expires</TableHeaderCell>
                  <TableHeaderCell className="w-[150px]">Last used</TableHeaderCell>
                  <TableHeaderCell className="w-[150px]" align="right">
                    Access
                  </TableHeaderCell>
                </TableRow>
              </TableHead>
              <TableBody>
                {rows.map((credential) => (
                  <CredentialRow
                    key={credential.id}
                    credential={credential}
                    createdBy={names.get(credential.ownerId)}
                    onRevoke={() => setRevoking(credential)}
                  />
                ))}
              </TableBody>
            </Table>
          )}
        </DataRegion>
      )}
    </div>
  );
}

function CredentialRow({
  credential,
  createdBy,
  onRevoke,
}: {
  credential: CiCredential;
  createdBy: string | undefined;
  onRevoke: () => void;
}) {
  const state = tokenState(credential);
  return (
    <TableRow data-testid="CiCredentials.Table.Row">
      <TableCell variant="title" subtitle={<Identifier variant="muted">{credential.tokenPrefix}</Identifier>}>
        {credential.name}
      </TableCell>
      <TableCell>{createdBy ?? EM_DASH}</TableCell>
      <TableCell className="text-ink-4">{formatDateTime(credential.createdAt)}</TableCell>
      <TableCell className="text-ink-4">
        {credential.expiresAt ? formatDateTime(credential.expiresAt) : 'Never'}
        {state === 'EXPIRED' && (
          <span className="ml-1.5">
            <Badge tone="skipped" data-testid="CiCredentials.Table.Row.Expired">
              expired
            </Badge>
          </span>
        )}
      </TableCell>
      <TableCell className="text-ink-4">
        {credential.lastUsedAt ? formatDateTime(credential.lastUsedAt) : EM_DASH}
      </TableCell>
      <TableCell align="right">
        {state === 'REVOKED' ? (
          <span className="text-[11.5px] text-ink-4" data-testid="CiCredentials.Table.Row.Revoked">
            Revoked {formatDateTime(credential.revokedAt)}
          </span>
        ) : (
          <Button size="sm" variant="danger" onClick={onRevoke} data-testid="CiCredentials.Table.Row.Revoke">
            Revoke
          </Button>
        )}
      </TableCell>
    </TableRow>
  );
}

/** Names the credential and its prefix: the prefix is what matches a pipeline's configuration. */
function RevokeCiCredentialDialog({
  projectId,
  credential,
  onClose,
}: {
  projectId: string;
  credential: CiCredential;
  onClose: () => void;
}) {
  const revoke = useRevokeCiCredential(projectId);
  const returnFocus = useReturnFocus();
  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent
        className="max-w-lg"
        onCloseAutoFocus={returnFocus}
        data-testid="CiCredentials.Revoke"
      >
        <DialogHeader>
          <DialogTitle>Revoke {credential.name}?</DialogTitle>
        </DialogHeader>
        <div className="mt-4 flex flex-col gap-3 text-[13px] leading-[1.55] text-ink-2">
          {revoke.error && (
            <div data-testid="CiCredentials.Revoke.Error">
              <Banner tone="bad">
                <span role="alert">{describeError(revoke.error).body}</span>
              </Banner>
            </div>
          )}
          <p className="m-0">
            The credential starting <Identifier variant="strong">{credential.tokenPrefix}</Identifier>{' '}
            stops working immediately, and any pipeline using it fails on its next run. This cannot
            be undone.
          </p>
        </div>
        <DialogFooter>
          <Button variant="quiet" onClick={onClose} data-testid="CiCredentials.Revoke.Cancel">
            Cancel
          </Button>
          <Button
            variant="danger"
            disabled={revoke.isPending}
            onClick={() => revoke.mutate(credential.id, { onSuccess: onClose })}
            data-testid="CiCredentials.Revoke.Confirm"
          >
            {revoke.isPending ? 'Revoking…' : 'Revoke credential'}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
