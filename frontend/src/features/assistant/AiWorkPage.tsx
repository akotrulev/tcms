/**
 * S4 — `/projects/:projectId/ai`: AI work waiting, running and done (spec `## Experience`, AC12–AC14,
 * AC19, AC20). Anyone who reads the project sees it; its actions need `project:contribute` and are
 * disabled, not hidden, without it.
 *
 * **Run on my key** is a plain call and not a mutation: the key would stay in the query client's cache.
 */
import { useQueryClient } from '@tanstack/react-query';
import { Sparkles } from 'lucide-react';
import { useState } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import {
  AI_JOB_PAGE_SIZE,
  keys,
  useAiJobAction,
  useAiJobs,
  useAssist,
  useRequestSorting,
  useServerAgent,
} from '../../api/queries';
import type { AiJob, AiJobPage } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge, Banner, type BadgeTone } from '../../components/kit';
import { Table, TableBody, TableHead, TableHeaderCell, TableRow } from '../../components/kit/Table';
import { Button } from '../../components/ui';
import { useCan } from '../../auth/useCan';
import { describeGatewayError } from '../../lib/describeError';
import { formatAge, formatCount } from '../../lib/format';
import { AI_JOB_STATE_LABELS, AI_JOB_WAITING_LABELS } from '../../lib/labels';
import { NotFoundPage } from '../NotFoundPage';
import { serverAgentSummary } from '../settings/serverAgentSummary';
import { runJob } from './gatewayClient';
import { useModelKey } from './keyStore';

const TEST_ID = 'AiWork';
const AWAIT_REQUESTED_JOB_MS = 30_000;

const TONES = {
  QUEUED: 'steel',
  WAITING: 'blocked',
  RUNNING: 'steel',
  DONE: 'passed',
  FAILED: 'failed',
  CANCELLED: 'plain',
} satisfies Record<AiJob['state'], BadgeTone>;

export function AiWorkPage() {
  const { projectId = '' } = useParams();
  const assist = useAssist();
  if (assist.data?.enabled === false) return <NotFoundPage />;

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="AI work"
        subtitle="What AI has been asked to do in this project, and what is waiting."
      />
      <DataRegion testId={`${TEST_ID}.Assist`} state={{ ...assist, refetch: () => void assist.refetch() }}>
        {() => <Work projectId={projectId} />}
      </DataRegion>
    </div>
  );
}

function Work({ projectId }: { projectId: string }) {
  const [params, setParams] = useSearchParams();
  const page = Math.max(0, Number(params.get('page') ?? 0) || 0);
  const request = useRequestSorting(projectId);
  const jobs = useAiJobs(projectId, page, request.data?.queued ? request.submittedAt + AWAIT_REQUESTED_JOB_MS : 0);

  return (
    <>
      <AgentLine projectId={projectId} />
      <SortUnsorted projectId={projectId} request={request} />
      <DataRegion
        testId={`${TEST_ID}.Region`}
        state={{ ...jobs, refetch: () => void jobs.refetch() }}
        isEmpty={(data) => data.total === 0}
        empty={{
          icon: Sparkles,
          title: 'No AI work yet',
          body: 'Work that AI is asked to do in this project is listed here.',
          testId: `${TEST_ID}.Empty`,
        }}
      >
        {(data) => <Jobs projectId={projectId} data={data} onPage={(next) => setParams(next ? { page: String(next) } : {})} />}
      </DataRegion>
    </>
  );
}

const queuedText = (queued: number) =>
  queued === 0 ? 'None needed it.' : `Queued ${formatCount(queued)} ${queued === 1 ? 'issue' : 'issues'}.`;

function SortUnsorted({ projectId, request }: { projectId: string; request: ReturnType<typeof useRequestSorting> }) {
  return (
    <div className="mb-3 flex flex-wrap items-center gap-2">
      <PermissionGate projectId={projectId} permission="project:contribute">
        {({ allowed }) => (
          <Button
            size="sm"
            disabled={!allowed || request.isPending}
            onClick={() => request.mutate()}
            data-testid={`${TEST_ID}.SortUnsortedButton`}
          >
            Sort unsorted issues
          </Button>
        )}
      </PermissionGate>
      <span role="status" className="text-[12.5px] text-ink-3">
        {request.data && !request.isPending ? queuedText(request.data.queued) : ''}
      </span>
    </div>
  );
}

function AgentLine({ projectId }: { projectId: string }) {
  const agent = useServerAgent(projectId);
  const gate = useCan(projectId);
  if (!agent.data) return null;

  return (
    <p className="m-0 mb-3 text-[13px] text-ink-3" data-testid={`${TEST_ID}.ServerAgent`}>
      Server agent: {serverAgentSummary(agent.data)}
      {gate.can('project:settings') && (
        <>
          {' · '}
          <RouterLink to={`/projects/${projectId}/settings/server-agent`} className="text-steel">
            Settings
          </RouterLink>
        </>
      )}
    </p>
  );
}

function Jobs({ projectId, data, onPage }: { projectId: string; data: AiJobPage; onPage: (page: number) => void }) {
  const pages = Math.ceil(data.total / AI_JOB_PAGE_SIZE);

  return (
    <>
      <Table data-testid={`${TEST_ID}.List`}>
        <TableHead>
          <TableRow>
            {['What', 'State', 'Triggered by', 'Paid by', 'Model', 'Tokens', 'When', 'Actions'].map((head) => (
              <TableHeaderCell key={head}>{head}</TableHeaderCell>
            ))}
          </TableRow>
        </TableHead>
        <TableBody>
          {data.items.map((job) => (
            <Row key={job.id} projectId={projectId} job={job} />
          ))}
        </TableBody>
      </Table>
      {pages > 1 && (
        <div className="mt-2 flex items-center gap-2 text-[12.5px] text-ink-3">
          <Button size="sm" disabled={data.page === 0} onClick={() => onPage(data.page - 1)} data-testid={`${TEST_ID}.Previous`}>
            Newer
          </Button>
          <span>
            Page {data.page + 1} of {pages}
          </span>
          <Button size="sm" disabled={data.page + 1 >= pages} onClick={() => onPage(data.page + 1)} data-testid={`${TEST_ID}.Next`}>
            Older
          </Button>
        </div>
      )}
    </>
  );
}

const paidBy = (job: AiJob) =>
  job.payer === 'SERVER_AGENT' ? 'Server agent' : job.payer === 'PERSON' ? (job.paidBy?.displayName ?? 'A person') : '—';

const CELL = 'border-b border-line px-3.5 py-2.5 align-top';

function Row({ projectId, job }: { projectId: string; job: AiJob }) {
  const tokens = job.inputTokens + job.outputTokens;

  return (
    <TableRow data-testid={`${TEST_ID}.Row`}>
      <td className={CELL}>
        <span className="text-ink">{job.title}</span>
        {job.summary && <p className="m-0 mt-1 max-w-[360px] text-[12px] text-ink-3">{job.summary}</p>}
      </td>
      <td className={CELL}>
        <Badge tone={TONES[job.state]}>{AI_JOB_STATE_LABELS[job.state]}</Badge>
        {job.waitingReason && <p className="m-0 mt-1 text-[12px] text-ink-3">{AI_JOB_WAITING_LABELS[job.waitingReason]}</p>}
        {job.errorCode && <p className="m-0 mt-1 text-[12px] text-ink-3">{job.errorCode}</p>}
      </td>
      <td className={CELL}>{job.requestedBy?.displayName ?? 'Automatic'}</td>
      <td className={CELL}>{paidBy(job)}</td>
      <td className={CELL}>{job.model ?? '—'}</td>
      <td className={CELL}>{tokens > 0 ? formatCount(tokens) : '—'}</td>
      <td className={CELL}>{formatAge(job.createdAt)}</td>
      <td className={CELL}>
        <RowActions projectId={projectId} job={job} />
      </td>
    </TableRow>
  );
}

function RowActions({ projectId, job }: { projectId: string; job: AiJob }) {
  const action = useAiJobAction(projectId);
  const waiting = job.state === 'WAITING' || job.state === 'QUEUED';

  return (
    <div className="flex flex-col items-start gap-1.5">
      <div className="flex flex-wrap gap-1.5">
        {waiting && <RunOnMyKey projectId={projectId} jobId={job.id} />}
        {(waiting || job.state === 'RUNNING') && (
          <PermissionGate projectId={projectId} permission="project:contribute">
            {({ allowed }) => (
              <Button
                size="sm"
                disabled={!allowed || action.isPending}
                onClick={() => action.mutate({ jobId: job.id, action: 'cancel' })}
                data-testid={`${TEST_ID}.CancelButton`}
              >
                Cancel
              </Button>
            )}
          </PermissionGate>
        )}
        {job.state === 'FAILED' && (
          <PermissionGate projectId={projectId} permission="project:contribute">
            {({ allowed }) => (
              <Button
                size="sm"
                disabled={!allowed || action.isPending}
                onClick={() => action.mutate({ jobId: job.id, action: 'retry' })}
                data-testid={`${TEST_ID}.RetryButton`}
              >
                Retry
              </Button>
            )}
          </PermissionGate>
        )}
      </div>
    </div>
  );
}

function RunOnMyKey({ projectId, jobId }: { projectId: string; jobId: string }) {
  const client = useQueryClient();
  const modelKey = useModelKey();
  const gate = useCan(projectId);
  const [busy, setBusy] = useState(false);
  const [problem, setProblem] = useState<ReturnType<typeof describeGatewayError>>();

  // With nothing to run on, the way forward is the key; a person who may not run it gets the button,
  // disabled, with the reason.
  if (!modelKey && gate.can('project:contribute')) {
    return (
      <Button size="sm" asChild>
        <RouterLink to="/account/ai" data-testid={`${TEST_ID}.AddKeyLink`}>
          Add your key
        </RouterLink>
      </Button>
    );
  }

  const run = async () => {
    if (!modelKey) return;
    setBusy(true);
    setProblem(undefined);
    const reread = () => client.invalidateQueries({ queryKey: keys.aiJobsRoot(projectId) });
    try {
      await runJob(jobId, projectId, modelKey);
      await reread();
    } catch (error) {
      setProblem(describeGatewayError(error));
      // Taken, gone or no longer mine: the row is out of date.
      await reread();
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PermissionGate projectId={projectId} permission="project:contribute">
        {({ allowed }) => (
          <Button
            size="sm"
            variant="primary"
            disabled={!allowed || busy}
            aria-busy={busy}
            onClick={() => void run()}
            data-testid={`${TEST_ID}.RunButton`}
          >
            Run on my key
          </Button>
        )}
      </PermissionGate>
      {problem && (
        <Banner tone="bad" className="basis-full" data-testid={`${TEST_ID}.RunFailed`}>
          <span role="alert">
            <strong>{problem.title}.</strong> {problem.body}{' '}
            {problem.action === 'key' && <RouterLink to="/account/ai">Check your key</RouterLink>}
          </span>
        </Banner>
      )}
    </>
  );
}
