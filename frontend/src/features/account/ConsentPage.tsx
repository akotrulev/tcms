/**
 * S6 — `/assistant/consent?request=<id>`: an outside assistant asks to act as the person (spec
 * `## Experience`, AC21–AC23).
 *
 * **Allow** mints an ordinary assistant token and hands it to the gateway as the proof of who they are;
 * the session never goes. Neither the mint nor the approval is a mutation, because the token would stay
 * in the query client's cache. What was minted is revoked if the approval does not go through.
 *
 * The client's name is text somebody else chose, so the host it returns to leads.
 */
import { useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { Link as RouterLink, useSearchParams } from 'react-router-dom';
import { TIMEOUTS, api, ApiError } from '../../api/client';
import { keys, useAssist, useAuthorization, useProjects } from '../../api/queries';
import type { IssuedAssistant, Project } from '../../api/types';
import { useAuth } from '../../auth/useAuth';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Checkbox } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { describeError, describeGatewayError } from '../../lib/describeError';
import { leaveApp } from '../../lib/leaveApp';
import { approveAuthorization, denyAuthorization, type Authorization } from '../assistant/gatewayClient';
import { NotFoundPage } from '../NotFoundPage';

const TEST_ID = 'Consent';

export function ConsentPage() {
  const assist = useAssist();
  if (assist.data?.enabled === false) return <NotFoundPage />;

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="Allow an assistant"
        subtitle="An outside assistant is asking to work in this product as you."
      />
      <div className="max-w-[640px]">
        <DataRegion testId={`${TEST_ID}.Assist`} state={{ ...assist, refetch: () => void assist.refetch() }}>
          {() => <Request />}
        </DataRegion>
      </div>
    </div>
  );
}

const isGone = (error: unknown) => error instanceof ApiError && [400, 404, 410].includes(error.status);

function Request() {
  const [params] = useSearchParams();
  const id = params.get('request') ?? '';
  const request = useAuthorization(id);

  if (!id || (request.isError && isGone(request.error))) {
    return (
      <Banner tone="warn" data-testid={`${TEST_ID}.Expired`}>
        <span role="alert">
          This request has expired or does not exist. Nothing was allowed. Start the connection again from the
          assistant.
        </span>
      </Banner>
    );
  }

  return (
    <DataRegion testId={`${TEST_ID}.Request`} state={{ ...request, refetch: () => void request.refetch() }}>
      {(authorization) => <Decide authorization={authorization} />}
    </DataRegion>
  );
}

/** `<client> · <person> · <4 characters>`: a live token's name is unique in the company. */
function tokenName(client: string, person: string): string {
  const random = [...crypto.getRandomValues(new Uint8Array(4))].map((byte) => (byte % 36).toString(36)).join('');
  return `${client.slice(0, 60)} · ${person.slice(0, 50)} · ${random}`;
}

function Decide({ authorization }: { authorization: Authorization }) {
  const client = useQueryClient();
  const { user } = useAuth();
  const projects = useProjects();
  const askedToWrite = authorization.grantScopes.some((scope) => scope.id === 'write');
  const [projectId, setProjectId] = useState('');
  const [mayWrite, setMayWrite] = useState(true);
  const [busy, setBusy] = useState(false);
  const [failure, setFailure] = useState<string>();

  const follow = (redirectTo: string) => {
    if (leaveApp(redirectTo)) return true;
    setFailure('The assistant gave an address this app will not open.');
    return false;
  };

  const allow = async () => {
    setBusy(true);
    setFailure(undefined);
    let minted: IssuedAssistant | undefined;
    let followed = false;
    try {
      minted = await api.post<IssuedAssistant>(
        '/me/assistants',
        { name: tokenName(authorization.clientName, user?.displayName ?? ''), projectId },
        { timeoutMs: TIMEOUTS.interactive },
      );
      const scopes = askedToWrite && mayWrite ? ['read', 'write'] : ['read'];
      followed = follow(await approveAuthorization(authorization.id, scopes, minted.secret));
    } catch (error) {
      setFailure(minted ? describeGatewayError(error).body : describeError(error).body);
    }
    if (minted && !followed) {
      try {
        await api.del<void>(`/me/assistants/${encodeURIComponent(minted.assistant.id)}`, {
          timeoutMs: TIMEOUTS.interactive,
        });
      } catch {
        setFailure(`Nothing was connected, but its token is still live. Revoke “${minted.assistant.name}” under AI assistants.`);
      }
    }
    void client.invalidateQueries({ queryKey: keys.myAssistants });
    // Stays busy once the browser is leaving, so a second press cannot connect twice.
    if (!followed) setBusy(false);
  };

  const deny = async () => {
    setBusy(true);
    setFailure(undefined);
    try {
      if (follow(await denyAuthorization(authorization.id))) return;
    } catch (error) {
      setFailure(describeGatewayError(error).body);
    }
    setBusy(false);
  };

  return (
    <Panel title="The request" testId={`${TEST_ID}.Panel`}>
      <div className="flex flex-col gap-3 text-[13px] text-ink-2">
        <p className="m-0">
          You will be sent back to{' '}
          <strong className="text-ink" data-testid={`${TEST_ID}.Host`}>
            {authorization.redirectHost}
          </strong>
          . It calls itself <span data-testid={`${TEST_ID}.Client`}>{authorization.clientName}</span>.
        </p>

        <Field label="Project" htmlFor="consent-project" help="It sees this project only.">
          <NativeSelect
            id="consent-project"
            value={projectId}
            onChange={(event) => setProjectId(event.target.value)}
            data-testid={`${TEST_ID}.ProjectSelect`}
          >
            <option value="">Pick a project</option>
            {(projects.data ?? []).map((project: Project) => (
              <option key={project.id} value={project.id}>
                {project.name}
              </option>
            ))}
          </NativeSelect>
        </Field>

        {askedToWrite ? (
          <label className="flex items-center gap-2">
            <Checkbox
              checked={mayWrite}
              onCheckedChange={(checked) => setMayWrite(checked === true)}
              data-testid={`${TEST_ID}.WriteCheckbox`}
            />
            May also change things
          </label>
        ) : (
          <p className="m-0">It asks only to read.</p>
        )}

        <div data-testid={`${TEST_ID}.Never`}>
          <p className="m-0 font-semibold text-ink">It can never</p>
          <ul className="m-0 mt-1 pl-4">
            <li>delete anything</li>
            <li>change project settings or people</li>
            <li>do more than you, or more than a Member can</li>
            <li>reach any other project or company</li>
          </ul>
        </div>

        {failure && (
          <Banner tone="bad" data-testid={`${TEST_ID}.Failed`}>
            <span role="alert">{failure}</span>
          </Banner>
        )}

        <div className="flex gap-2">
          <Button
            variant="primary"
            disabled={busy || !projectId}
            onClick={() => void allow()}
            data-testid={`${TEST_ID}.AllowButton`}
          >
            Allow
          </Button>
          <Button disabled={busy} onClick={() => void deny()} data-testid={`${TEST_ID}.DenyButton`}>
            Deny
          </Button>
        </div>

        <p className="m-0 text-[12px] text-ink-4">
          You can revoke it at any time under <RouterLink to="/account/assistants">AI assistants</RouterLink>.
        </p>
      </div>
    </Panel>
  );
}
