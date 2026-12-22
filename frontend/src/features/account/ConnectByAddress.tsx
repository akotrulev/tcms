/**
 * S5's second half (spec `## Experience`, AC21, AC22): the address an outside assistant connects to,
 * and the ones connected that way. Shown only with AI on. The gateway being down fails this region and
 * leaves the token list beside it working.
 */
import { Plug } from 'lucide-react';
import { useState } from 'react';
import { useAssist, useGrants, useProjects, useRevokeGrant } from '../../api/queries';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { CopyField } from '../../components/CopyField';
import { DataRegion } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { Badge } from '../../components/kit';
import { Button } from '../../components/ui';
import { MCP_PATH } from '../../lib/clientSetup';
import { describeGatewayError } from '../../lib/describeError';
import { formatAge } from '../../lib/format';
import type { Grant } from '../assistant/gatewayClient';

const TEST_ID = 'Assistants';

export function ConnectByAddress() {
  const enabled = useAssist().data?.enabled === true;
  const grants = useGrants(enabled);
  if (!enabled) return null;

  return (
    <div className="mt-3.5 flex max-w-[1180px] flex-col gap-3.5">
      <Panel title="Connect by address" testId={`${TEST_ID}.Address`}>
        <p className="m-0 mb-2.5 text-[12.5px] text-ink-2">
          Give your assistant this address. It sends you back here to allow it, with no token to paste.
        </p>
        <CopyField label="Address" value={`${window.location.origin}${MCP_PATH}`} testId={`${TEST_ID}.McpAddress`} />
      </Panel>

      <DataRegion
        testId={`${TEST_ID}.Apps`}
        state={{ ...grants, refetch: () => void grants.refetch() }}
        isEmpty={(rows) => rows.length === 0}
        empty={{
          icon: Plug,
          title: 'No connected apps',
          body: 'Apps you connect by address are listed here.',
          testId: `${TEST_ID}.Apps.Empty`,
        }}
      >
        {(rows) => <ConnectedApps rows={rows} />}
      </DataRegion>
    </div>
  );
}

function ConnectedApps({ rows }: { rows: Grant[] }) {
  const projects = useProjects();
  const revoke = useRevokeGrant();
  const [confirming, setConfirming] = useState<Grant>();

  const close = () => {
    setConfirming(undefined);
    revoke.reset();
  };

  return (
    <Panel title="Connected apps" testId={`${TEST_ID}.ConnectionList`}>
      <ul className="m-0 flex list-none flex-col gap-3 p-0">
        {rows.map((grant) => (
          <li key={grant.id} className="flex flex-wrap items-center gap-3 rounded-lg border border-line p-3" data-testid={`${TEST_ID}.App`}>
            <div className="min-w-0 flex-1 text-[12.5px] text-ink-2">
              <p className="m-0 font-semibold text-ink">{grant.clientName}</p>
              <p className="m-0 mt-1">
                {projects.data?.find((project) => project.id === grant.projectId)?.name ?? 'Project unknown'} ·{' '}
                {grant.grantScopes.includes('write') ? 'May change things' : 'Reads only'} ·{' '}
                {grant.lastUsedAt ? `last used ${formatAge(grant.lastUsedAt)}` : 'never used'}
              </p>
            </div>
            {grant.status === 'reauth_required' && <Badge tone="blocked">Needs reconnecting</Badge>}
            <Button size="sm" variant="danger" onClick={() => setConfirming(grant)} data-testid={`${TEST_ID}.RevokeButton`}>
              Revoke
            </Button>
          </li>
        ))}
      </ul>
      <ConfirmDialog
        open={confirming !== undefined}
        title={`Revoke ${confirming?.clientName ?? ''}?`}
        body="Its next call is refused. What it already did stays."
        confirmLabel="Revoke"
        busy={revoke.isPending}
        failure={revoke.isError ? describeGatewayError(revoke.error).body : undefined}
        onConfirm={() => confirming && revoke.mutate(confirming.id, { onSuccess: close })}
        onClose={close}
        testId={`${TEST_ID}.App.Confirm`}
      />
    </Panel>
  );
}
