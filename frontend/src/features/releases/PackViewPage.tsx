/**
 * Plan 044, S2 — what to check in one part of a cut release: the tester note, one entry per issue,
 * those closed by evidence apart, and every open question together. A closed release is read-only.
 *
 * Reading a pack costs the same permission as every write on it, so no control here is gated.
 */
import { useRef, useState } from 'react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import {
  useAssist,
  useClearVerdict,
  useFollowPackWriting,
  usePack,
  usePackWriteJobs,
  useRecordVerdict,
  useReleaseContents,
  useRequestPackWrite,
} from '../../api/queries';
import type { PackIssue, ReleaseContents, ReleasePack } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { ConfirmDialog } from '../../components/ConfirmDialog';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { Badge, Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { AI_JOB_WAITING_LABELS, areaTestStateLabels } from '../../lib/labels';
import { runbookPath, runPath } from '../../lib/runbookPaths';
import { toast } from '../../notifications/toast';
import { CopyPromptButton } from './CopyPromptButton';
import { PackEntryCard, type EntryActions } from './PackEntryCard';
import { PackNote } from './PackNote';
import { PackRuns } from './PackRuns';
import {
  openQuestions,
  partKey,
  partWriting,
  readPart,
  splitByEvidence,
  type PartAddress,
  type PartWriting,
} from './packView';
import { useEntryWrites } from './useEntryWrites';
import { VerdictDrawer } from './VerdictDrawer';

const TEST_ID = 'Pack';

/** How long the job list is watched after asking: the job is queued a moment after the request. */
const QUEUEING_MS = 20_000;

export function PackViewPage() {
  const { projectId = '', releaseId = '' } = useParams();
  const [params] = useSearchParams();
  const address = readPart(params);

  /* Another part is another page: nothing typed on this one follows it. */
  return (
    <PartPack
      key={`${releaseId}:${partKey(address)}`}
      projectId={projectId}
      releaseId={releaseId}
      address={address}
    />
  );
}

function PartPack({
  projectId,
  releaseId,
  address,
}: {
  projectId: string;
  releaseId: string;
  address: PartAddress;
}) {
  const ai = useAssist().data?.enabled === true;
  const [pollUntil, setPollUntil] = useState(0);
  const jobs = usePackWriteJobs(projectId, releaseId, { enabled: ai, pollUntil });
  const partJobs = jobs.data?.filter((job) => job.subjectKey === partKey(address));
  const writing = ai ? partWriting(partJobs ?? []) : null;
  useFollowPackWriting(releaseId, partJobs, jobs.refetch);

  const pack = usePack(releaseId, address.areaId, address.part, {
    poll: writing?.state === 'writing',
  });
  const contents = useReleaseContents(releaseId);
  const writes = useEntryWrites(releaseId, address, pack.refetch);
  const request = useRequestPackWrite(projectId, releaseId);
  useUnsavedWork(Object.keys(writes.drafts).length > 0, 'a sheet entry');

  const data = pack.data;
  const editable = contents.data?.status === 'CUT';
  const title = data ? `What to check: ${data.areaName ?? 'No area'}` : 'What to check';

  const askForWriting = (input: { keys: string[] } | { redraft: true }, asked: () => void) =>
    request.mutate(
      { ...address, ...input },
      {
        onSuccess: ({ parts }) => {
          setPollUntil(Date.now() + QUEUEING_MS);
          asked();
          toast(
            parts.length > 0
              ? 'Redraft asked for'
              : 'Nothing to redraft: a person edited every entry',
            { variant: parts.length > 0 ? 'success' : 'info' },
          );
        },
      },
    );

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={title}
        documentTitle={title}
        subtitle={data && `${data.stackName} ${data.version} · part ${data.part} of ${data.parts}`}
        meta={data && <PackMeta pack={data} closed={contents.data?.status === 'CLOSED'} />}
        actions={
          <>
            <Button size="sm" asChild>
              <RouterLink
                to={`/projects/${projectId}/releases/${releaseId}`}
                data-testid={`${TEST_ID}.BackToRelease`}
              >
                Release
              </RouterLink>
            </Button>
            <Button size="sm" asChild>
              <RouterLink
                to={runbookPath(projectId, address.areaId)}
                data-testid={`${TEST_ID}.RunbookLink`}
              >
                Runbook
              </RouterLink>
            </Button>
            <CopyPromptButton
              releaseId={releaseId}
              {...address}
              testId={`${TEST_ID}.CopyPromptButton`}
            />
            {ai && editable && (
              <Button
                size="sm"
                disabled={request.isPending}
                onClick={() => askForWriting({ redraft: true }, () => {})}
                data-testid={`${TEST_ID}.RedraftAllButton`}
              >
                Redraft all
              </Button>
            )}
          </>
        }
      />

      {writing && <WritingBanner writing={writing} />}
      {ai && jobs.isError && (
        <Banner tone="warn" data-testid={`${TEST_ID}.WritingUnknown`}>
          <span>Whether entries are being written could not be read.</span>
          <Button size="sm" onClick={() => void jobs.refetch()} data-testid={`${TEST_ID}.WritingRetry`}>
            Try again
          </Button>
        </Banner>
      )}

      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{
          data: data && contents.data ? { pack: data, contents: contents.data } : undefined,
          isPending: pack.isPending || contents.isPending,
          isError: pack.isError || contents.isError,
          error: pack.error ?? contents.error,
          dataUpdatedAt: pack.dataUpdatedAt,
          refetch: () => {
            void pack.refetch();
            void contents.refetch();
          },
        }}
      >
        {(loaded) => (
          <PackBody
            projectId={projectId}
            releaseId={releaseId}
            address={address}
            pack={loaded.pack}
            contents={loaded.contents}
            writes={writes}
            redraft={ai ? (key, asked) => askForWriting({ keys: [key] }, asked) : undefined}
            redrafting={request.isPending}
          />
        )}
      </DataRegion>
    </div>
  );
}

function PackMeta({ pack, closed }: { pack: ReleasePack; closed: boolean }) {
  return (
    <span className="flex flex-wrap items-center gap-2">
      <Badge tone="plain">{areaTestStateLabels[pack.testState]}</Badge>
      <span className="text-[11.5px] text-ink-3">
        {pack.owner ? `Owner: ${pack.owner.displayName}` : 'Nobody owns it'}
      </span>
      {pack.evidenceOnly && <Badge tone="steel">Close by evidence</Badge>}
      {closed && <Badge tone="plain">Closed, read only</Badge>}
    </span>
  );
}

function WritingBanner({ writing }: { writing: PartWriting }) {
  const reason = writing.state === 'waiting' && writing.reason;
  return (
    <Banner tone="neutral" data-testid={`${TEST_ID}.WritingBanner`}>
      <span role="status">
        {writing.state === 'writing'
          ? 'Entries are being written.'
          : `Entries are waiting to be written${reason ? `: ${AI_JOB_WAITING_LABELS[reason]}` : ''}.`}
      </span>
    </Banner>
  );
}

function PackBody({
  projectId,
  releaseId,
  address,
  pack,
  contents,
  writes,
  redraft,
  redrafting,
}: {
  projectId: string;
  releaseId: string;
  address: PartAddress;
  pack: ReleasePack;
  contents: ReleaseContents;
  writes: ReturnType<typeof useEntryWrites>;
  /** Absent with AI off. */
  redraft?: (key: string, asked: () => void) => void;
  redrafting: boolean;
}) {
  const recordVerdict = useRecordVerdict(projectId, releaseId);
  const clearVerdict = useClearVerdict(projectId, releaseId);
  const [recording, setRecording] = useState<{ key: string; opener: HTMLElement } | null>(null);
  /* The held entry a redraft is being confirmed for, and the button that asked. */
  const [asking, setAsking] = useState<string | null>(null);
  const askedBy = useRef<HTMLElement | null>(null);
  const askedEditor = pack.issues.find((issue) => issue.key === asking)?.entry?.editedBy;
  const page = useRef<HTMLDivElement>(null);
  const editable = contents.status === 'CUT';
  const recordingRow = contents.issues.find((row) => row.key === recording?.key);
  const verdictSaving = [
    recordVerdict.isPending ? recordVerdict.variables.key : null,
    clearVerdict.isPending ? clearVerdict.variables.key : null,
  ];
  const { toRun, evidenceOnly } = splitByEvidence(pack.issues);
  const questions = openQuestions(pack.issues);

  const actionsOf = (issue: PackIssue): EntryActions => ({
    recording: verdictSaving.includes(issue.key),
    onRecord: (from) => setRecording({ key: issue.key, opener: from }),
    onEdit: () => writes.edit(issue.key, issue.entry),
    onChange: (next) => writes.change(issue.key, next),
    onSave: () => writes.submit(issue.key),
    onCancel: () => writes.cancel(issue.key),
    redrafting,
    onRedraft:
      redraft &&
      ((from) => {
        if (!issue.entry?.held) {
          redraft(issue.key, () => {});
          return;
        }
        askedBy.current = from;
        setAsking(issue.key);
      }),
    onToggle: (flag) => {
      if (issue.entry) writes.toggle(issue.key, issue.entry, flag);
    },
  });

  const card = (issue: PackIssue) => (
    <PackEntryCard
      key={issue.key}
      issue={issue}
      draft={writes.drafts[issue.key]}
      saving={writes.saving.has(issue.key)}
      toggling={writes.saving.get(issue.key) ?? null}
      refusal={writes.refusals[issue.key]}
      actions={editable ? actionsOf(issue) : undefined}
      links={{
        testPath: (testId) => runbookPath(projectId, address.areaId, testId),
        runPath: (runId) => runPath(projectId, releaseId, runId),
      }}
    />
  );
  /* One flat list: an entry that changes sides is moved, not remounted, and keeps the focus. */
  const rows = [
    ...toRun.map(card),
    ...(evidenceOnly.length > 0
      ? [
          <li key="evidence-only" data-testid={`${TEST_ID}.EvidenceOnly`}>
            <h2 className="m-0 text-[13px] font-semibold text-ink">Close by evidence</h2>
          </li>,
          ...evidenceOnly.map(card),
        ]
      : []),
  ];

  return (
    <div ref={page} tabIndex={-1} className="mt-3 mb-4 flex flex-col gap-3">
      <PackNote releaseId={releaseId} address={address} note={pack.note} editable={editable} />
      <PackRuns
        projectId={projectId}
        releaseId={releaseId}
        address={address}
        contents={contents}
      />
      <h2 className="sr-only">Issues</h2>
      <ul className="m-0 flex list-none flex-col gap-3 p-0">{rows}</ul>

      <section
        aria-labelledby="pack-questions-heading"
        className="rounded-xl border border-line bg-panel px-4 py-3"
        data-testid={`${TEST_ID}.OpenQuestions`}
      >
        <h2 id="pack-questions-heading" className="m-0 text-[13px] font-semibold text-ink">
          Open questions
        </h2>
        {questions.length === 0 ? (
          <p className="m-0 text-[12.5px] text-ink-3">No open question.</p>
        ) : (
          <ul className="m-0 mt-1 flex flex-col gap-1.5 pl-4 text-[13px] text-ink-2">
            {questions.map((asked) => (
              <li key={asked.id}>
                <span className="mr-2 font-mono text-[12px] text-ink-3">{asked.issueKey}</span>
                {asked.question}
                <span className="block text-[12px] text-ink-3">{`Assume: ${asked.assume}`}</span>
              </li>
            ))}
          </ul>
        )}
      </section>

      {recording && recordingRow && (
        <VerdictDrawer
          key={recordingRow.key}
          projectId={projectId}
          releaseId={releaseId}
          release={contents}
          issue={recordingRow}
          saving={verdictSaving.includes(recordingRow.key)}
          onRecord={(input) => recordVerdict.mutateAsync({ key: recordingRow.key, input })}
          onClear={(replaces) => clearVerdict.mutateAsync({ key: recordingRow.key, replaces })}
          onClose={() => setRecording(null)}
          opener={recording.opener}
          fallback={page}
        />
      )}

      <ConfirmDialog
        testId={`${TEST_ID}.RedraftDialog`}
        open={asking !== null}
        title={`Redraft ${asking}?`}
        body={`${askedEditor?.displayName ?? 'A person'} edited this entry. The next write replaces their text, and no earlier version is kept.`}
        confirmLabel="Redraft and replace"
        busy={redrafting}
        onConfirm={() => asking && redraft?.(asking, () => setAsking(null))}
        onClose={() => setAsking(null)}
        onCloseAutoFocus={(event) => {
          event.preventDefault();
          (askedBy.current?.isConnected ? askedBy.current : page.current)?.focus();
        }}
      />
    </div>
  );
}
