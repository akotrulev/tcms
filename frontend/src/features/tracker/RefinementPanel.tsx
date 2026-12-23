/**
 * Plan 048, S1 — the Refinement panel of an epic or story: ask for a proposal, follow the job, and accept,
 * edit or reject what was proposed. Nothing proposed reaches the issue until a person accepts it.
 *
 * "Proposal" alone means a proposed test case elsewhere, so the panel is named Refinement.
 *
 * Mount it under `key={issue.key}`: what is being typed belongs to one issue.
 */
import { useRef, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import {
  useAcceptRefinement,
  useAssist,
  useFollowRefinementJobs,
  useProjectWorkflow,
  useRefinement,
  useRefinementJobs,
  useRejectRefinement,
  useStacks,
} from '../../api/queries';
import type { AiJob, Issue, Refinement, RefinementItem } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button, Input } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { AI_JOB_WAITING_LABELS, REFINEMENT_BLOCKER_LABELS } from '../../lib/labels';
import { useModelKey } from '../assistant/keyStore';
import { RefinementItemRow } from './RefinementItemRow';
import { acceptItem, readRefusal, type ItemDraft } from './refinementDraft';
import { useRequestRefinement } from './useRequestRefinement';

const TEST_ID = 'Refinement';

export function RefinementPanel({ issue }: { issue: Issue }) {
  const refinement = useRefinement(issue.key);
  const ai = useAssist().data?.enabled === true;
  const asker = useRequestRefinement(issue.projectId);
  const jobs = useRefinementJobs(issue.projectId, {
    issueKey: issue.key,
    enabled: ai,
    pollUntil: asker.pollUntil,
  });
  useFollowRefinementJobs(issue.key, jobs.data);

  const { data } = refinement;
  if (data && !data.refinable && data.waiting.length === 0) return null;

  const job = jobs.data?.[0];

  return (
    <Panel title="Refinement" testId={TEST_ID}>
      <div className="flex flex-col gap-3">
        {ai && !refinement.isPending && data?.refinable !== false && (
          <AskRow issue={issue} asker={asker} job={job} asked={Boolean(data?.latest)} />
        )}
        {jobs.isError && (
          <Banner tone="warn" data-testid={`${TEST_ID}.JobsUnknown`}>
            <span>The AI work list could not be read.</span>
            <Button size="sm" onClick={() => void jobs.refetch()} data-testid={`${TEST_ID}.JobsRetryButton`}>
              Try again
            </Button>
          </Banner>
        )}
        {ai && data && !refinement.isFetching && <JobOutcome job={job} refinement={data} />}
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={{ ...refinement, refetch: () => void refinement.refetch() }}
        >
          {(loaded) => <Review issue={issue} refinement={loaded} />}
        </DataRegion>
      </div>
    </Panel>
  );
}

/** Asking, and the job while it runs or waits. */
function AskRow({
  issue,
  asker,
  job,
  asked,
}: {
  issue: Issue;
  asker: ReturnType<typeof useRequestRefinement>;
  job: AiJob | undefined;
  asked: boolean;
}) {
  const [note, setNote] = useState('');
  const hasKey = useModelKey() !== null;
  const writing = asker.asking || job?.state === 'QUEUED' || job?.state === 'RUNNING';
  const waiting = !writing && job?.state === 'WAITING';

  const ask = async () => {
    const sent = note.trim();
    if (await asker.request(issue.key, waiting ? undefined : sent || undefined)) setNote('');
  };

  return (
    <div className="flex flex-col gap-2">
      {writing && (
        <p className="m-0 text-[12.5px] text-ink-2" role="status" data-testid={`${TEST_ID}.Writing`}>
          The refinement is being written.
        </p>
      )}
      {waiting && (
        <p className="m-0 flex flex-wrap items-center gap-2 text-[12.5px] text-ink-2" data-testid={`${TEST_ID}.Waiting`}>
          <span role="status">
            {!hasKey && job.waitingReason === 'NEEDS_A_PERSON'
              ? 'Waiting for a key.'
              : `${job.waitingReason ? AI_JOB_WAITING_LABELS[job.waitingReason] : 'Waiting'}.`}
          </span>
          {!hasKey && (
            <RouterLink to="/account/ai" className="text-steel underline" data-testid={`${TEST_ID}.AddKeyLink`}>
              Add your AI key
            </RouterLink>
          )}
        </p>
      )}
      {(!waiting || hasKey) && (
        <PermissionGate projectId={issue.projectId} permission="project:contribute">
          {({ allowed }) => (
            <form
              className="flex flex-wrap items-end gap-2"
              onSubmit={(event) => {
                event.preventDefault();
                void ask();
              }}
            >
              {!waiting && (
                <Field label="Note (optional)" htmlFor={`refinement-note-${issue.key}`} className="flex-1 basis-60">
                  <Input
                    id={`refinement-note-${issue.key}`}
                    value={note}
                    maxLength={1000}
                    disabled={!allowed || writing}
                    onChange={(event) => setNote(event.target.value)}
                    data-testid={`${TEST_ID}.NoteInput`}
                  />
                </Field>
              )}
              <Button
                type="submit"
                size="sm"
                disabled={!allowed || writing}
                aria-busy={writing}
                data-testid={`${TEST_ID}.AskButton`}
              >
                {waiting ? 'Run on my key' : asked ? 'Ask again' : 'Ask for a proposal'}
              </Button>
            </form>
          )}
        </PermissionGate>
      )}
      {asker.problem && (
        <Banner tone="bad" data-testid={`${TEST_ID}.RunFailed`}>
          <span role="alert">
            <strong>{asker.problem.title}.</strong> {asker.problem.body}{' '}
            {asker.problem.action === 'key' && (
              <RouterLink to="/account/ai" data-testid={`${TEST_ID}.CheckKeyLink`}>
                Check your key
              </RouterLink>
            )}
          </span>
        </Banner>
      )}
    </div>
  );
}

/** How the newest job ended, when that is not something the list below already shows. */
function JobOutcome({ job, refinement }: { job: AiJob | undefined; refinement: Refinement }) {
  if (job?.state === 'FAILED') {
    return (
      <p className="m-0 text-[12.5px] text-ink-2" data-testid={`${TEST_ID}.JobFailed`}>
        {`The last run failed. ${job.summary ?? job.errorCode ?? ''}`.trim()}
      </p>
    );
  }
  const filedNothing =
    job?.state === 'DONE' &&
    refinement.waiting.length === 0 &&
    (!refinement.latest || Date.parse(refinement.latest.createdAt) < Date.parse(job.createdAt));
  if (!filedNothing) return null;

  return (
    <p className="m-0 text-[12.5px] text-ink-2" data-testid={`${TEST_ID}.NothingToAdd`}>
      {job.summary ?? 'The last run found nothing to add.'}
    </p>
  );
}

/** The latest round and what waits for a decision. */
function Review({ issue, refinement }: { issue: Issue; refinement: Refinement }) {
  const { latest, waiting, refinable } = refinement;
  const epic = issue.type.level === 'EPIC';
  const hasIssues = waiting.some((item) => item.kind === 'ISSUE');
  const workflow = useProjectWorkflow(issue.projectId);
  const stacks = useStacks(issue.projectId, { enabled: hasIssues });
  const types = workflow.data?.types.filter((type) => type.level === (epic ? 'STORY' : 'TASK')) ?? [];

  const [drafts, setDrafts] = useState<Partial<Record<string, ItemDraft>>>({});
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const accept = useAcceptRefinement(issue.key, issue.projectId);
  const reject = useRejectRefinement(issue.key);
  const list = useRef<HTMLDivElement>(null);

  const chosen = waiting.filter((item) => selected.has(item.id));
  const deciding = accept.isPending || reject.isPending;
  const refusal = accept.error
    ? readRefusal(accept.error, accept.variables.items.map((item) => item.itemId))
    : reject.error
      ? readRefusal(reject.error, reject.variables.itemIds)
      : null;

  /* The decided rows go, and the focus would go with them. */
  const settle = { onSuccess: () => list.current?.focus() };
  const acceptItems = (items: readonly RefinementItem[]) => {
    reject.reset();
    accept.mutate({ items: items.map((item) => acceptItem(item, drafts[item.id])) }, settle);
  };
  const rejectItem = (itemId: string) => {
    accept.reset();
    reject.mutate({ itemIds: [itemId] }, settle);
  };

  const select = (itemId: string, on: boolean) =>
    setSelected((current) => {
      const next = new Set(current);
      if (on) next.add(itemId);
      else next.delete(itemId);
      return next;
    });

  const group = (title: string, testId: string, items: readonly RefinementItem[]) =>
    items.length > 0 && (
      <section aria-label={title}>
        <h3 className="m-0 mb-1 text-[12px] font-semibold text-ink-2">{title}</h3>
        <ul className="m-0 list-none p-0" data-testid={`${TEST_ID}.${testId}`}>
          {items.map((item) => (
            <RefinementItemRow
              key={item.id}
              projectId={issue.projectId}
              item={item}
              draft={drafts[item.id]}
              selected={selected.has(item.id)}
              errors={refusal?.items[item.id]}
              deciding={deciding}
              reviewable={refinable}
              types={types}
              stacks={stacks.data ?? []}
              alwaysStacked={!epic}
              onSelect={(on) => select(item.id, on)}
              onDraft={(draft) => setDrafts((current) => ({ ...current, [item.id]: draft }))}
              onAccept={() => acceptItems([item])}
              onReject={() => rejectItem(item.id)}
            />
          ))}
        </ul>
      </section>
    );

  const issues = waiting.filter((item) => item.kind === 'ISSUE');
  const decided = refinement.acceptedCount + refinement.rejectedCount;

  return (
    <div ref={list} tabIndex={-1} role="group" aria-label="Proposed items" className="flex flex-col gap-3">
      {refinement.blockedBy && (
        <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Blocked`}>
          {REFINEMENT_BLOCKER_LABELS[refinement.blockedBy]}
        </p>
      )}
      {latest && (
        <div className="flex flex-col gap-1">
          <p className="m-0 text-[11.5px] text-ink-4" data-testid={`${TEST_ID}.Round`}>
            {`Round ${latest.round} · filed by ${filedBy(latest)} · ${formatDateTime(latest.createdAt)}`}
          </p>
          {latest.summary && <p className="m-0 text-[12.5px] text-ink-2">{latest.summary}</p>}
        </div>
      )}
      {latest && latest.questions.length > 0 && (
        <div data-testid={`${TEST_ID}.Questions`}>
          <h3 className="m-0 mb-1 text-[12px] font-semibold text-ink-2">Questions</h3>
          <ul className="m-0 pl-4 text-[12.5px] text-ink">
            {latest.questions.map((question) => (
              <li key={question}>{question}</li>
            ))}
          </ul>
          <p className="m-0 mt-1 text-[11.5px] text-ink-4">Answer in a comment, or in the note when you ask again.</p>
        </div>
      )}
      {!latest && waiting.length === 0 && (
        <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.Never`}>
          Nothing proposed yet.
        </p>
      )}
      {waiting.length === 0 && decided > 0 && (
        <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.AllDecided`}>
          Everything proposed has been decided.
        </p>
      )}
      {refusal?.general && (
        <Banner tone="bad" data-testid={`${TEST_ID}.Refused`}>
          <span role="alert">{refusal.general}</span>
        </Banner>
      )}
      {group('Criteria', 'Criteria', waiting.filter((item) => item.kind === 'CRITERION'))}
      {group('Stories', 'Stories', epic ? issues.filter((item) => !item.stack) : [])}
      {group('Tasks', 'Tasks', epic ? issues.filter((item) => item.stack) : issues)}
      {refinable && waiting.length > 0 && (
        <PermissionGate projectId={issue.projectId} permission="issue:write">
          {({ allowed }) => (
            <div className="flex flex-wrap justify-end gap-2">
              <Button
                size="sm"
                disabled={!allowed || deciding || chosen.length === 0}
                onClick={() => acceptItems(chosen)}
                data-testid={`${TEST_ID}.AcceptSelectedButton`}
              >
                Accept selected
              </Button>
              <Button
                size="sm"
                variant="primary"
                disabled={!allowed || deciding}
                aria-busy={accept.isPending}
                onClick={() => acceptItems(waiting)}
                data-testid={`${TEST_ID}.AcceptAllButton`}
              >
                Accept all
              </Button>
            </div>
          )}
        </PermissionGate>
      )}
      {(latest || decided > 0) && (
        <p className="m-0 text-[11.5px] text-ink-4" role="status" data-testid={`${TEST_ID}.Decided`}>
          {`${refinement.acceptedCount} accepted, ${refinement.rejectedCount} rejected so far`}
        </p>
      )}
    </div>
  );
}

function filedBy({ createdBy, byAssistant }: NonNullable<Refinement['latest']>): string {
  const name = createdBy?.displayName;
  if (!byAssistant) return name ?? 'somebody';
  return name ? `${name}’s assistant` : 'an assistant';
}
