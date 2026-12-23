/** Plan 046, S3 — `findings/new?runId=&testId=`: a finding written from a run, and from one of its results (D19). */
import { useState, type FormEvent } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { newIntentKey } from '../../api/client';
import { useCreateFinding, useReleaseContents, useRunbookRun, useStacks } from '../../api/queries';
import type { ReleaseContents, RunbookRun, RunResult } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { AttachmentView } from '../../components/AttachmentView';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { findingPath } from '../../lib/findingPaths';
import { DraftFiles } from './FindingFiles';
import { EMPTY_REPORT, reportOf, type ReportValues } from './findingReport';
import { FindingReportForm, type ChangeReport } from './FindingReportForm';
import { useFocusFirstError } from './useFocusFirstError';
import { BackLinks, Failure } from './findingPageParts';
import { TEST_ID, fieldErrorsOf, useDrafts } from './findingPageState';

export function NewFinding({ projectId, releaseId }: { projectId: string; releaseId: string }) {
  const [params] = useSearchParams();
  const runId = params.get('runId') ?? '';
  const testId = params.get('testId');
  const run = useRunbookRun(releaseId, runId);
  const contents = useReleaseContents(releaseId);

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title="New finding"
        documentTitle="New finding"
        actions={<BackLinks projectId={projectId} releaseId={releaseId} />}
      />
      {runId === '' ? (
        <Banner tone="warn" data-testid={`${TEST_ID}.NoRun`}>
          <span>A finding is written from a run. Open one of the release’s runs to write it.</span>
        </Banner>
      ) : (
        <DataRegion
          testId={`${TEST_ID}.Content`}
          state={{
            data:
              run.data && contents.data ? { run: run.data, contents: contents.data } : undefined,
            isPending: run.isPending || contents.isPending,
            isError: run.isError || contents.isError,
            error: run.error ?? contents.error,
            refetch: () => {
              void run.refetch();
              void contents.refetch();
            },
          }}
        >
          {(loaded) =>
            loaded.contents.status === 'CLOSED' ? (
              <Banner tone="neutral" data-testid={`${TEST_ID}.ClosedBanner`}>
                <span>This release is closed, so no new finding is recorded in it.</span>
              </Banner>
            ) : (
              <NewFindingForm
                key={`${runId}:${testId ?? ''}`}
                projectId={projectId}
                releaseId={releaseId}
                run={loaded.run}
                contents={loaded.contents}
                testId={testId}
              />
            )
          }
        </DataRegion>
      )}
    </div>
  );
}

/** What a finding written from a result starts with (D19). */
function startingFrom(run: RunbookRun, result: RunResult | undefined): ReportValues {
  return {
    ...EMPTY_REPORT,
    title: result?.title.slice(0, 200) ?? '',
    actual: result?.observed ?? '',
    foundInKey: result?.carries[0]?.issueKey ?? '',
    environment: run.environment,
    build: run.build,
  };
}

function NewFindingForm({
  projectId,
  releaseId,
  run,
  contents,
  testId,
}: {
  projectId: string;
  releaseId: string;
  run: RunbookRun;
  contents: ReleaseContents;
  testId: string | null;
}) {
  const result = run.results.find((candidate) => candidate.testId === testId);
  const [initial] = useState(() => startingFrom(run, result));
  const [values, setValues] = useState(initial);
  const [intentKey] = useState(newIntentKey);
  const [titleMissing, setTitleMissing] = useState(false);
  const files = useDrafts();
  const stacks = useStacks(projectId, { includeArchived: true });
  const gate = useCan(projectId);
  const create = useCreateFinding(projectId, releaseId);
  const form = useFocusFirstError(titleMissing, create.error);
  const navigate = useNavigate();
  useUnsavedWork(values !== initial || files.drafts.length > 0, 'a finding report');

  const change: ChangeReport = (part, value) =>
    setValues((current) => ({ ...current, [part]: value }));

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!values.title.trim()) {
      setTitleMissing(true);
      return;
    }
    create.mutate(
      {
        input: {
          ...reportOf(
            values,
            result?.testId ?? null,
            files.drafts.map((draft) => draft.id),
          ),
          runId: run.id,
        },
        intentKey,
      },
      {
        onSuccess: (saved) =>
          void navigate(findingPath(projectId, releaseId, saved.id), { replace: true }),
      },
    );
  };

  const errors = fieldErrorsOf(create.error);
  const reason = gate.reason('project:contribute');

  return (
    <form ref={form} noValidate onSubmit={submit} className="mb-4 flex flex-col gap-3">
      <p className="m-0 text-[12.5px] text-ink-3">
        {result
          ? `From ${result.key} of run ${run.number}.`
          : testId
            ? `That test has no result in run ${run.number}, so none is cited.`
            : `From run ${run.number}.`}
      </p>
      <Panel title="Report" testId={`${TEST_ID}.Report`}>
        <FindingReportForm
          projectId={projectId}
          values={values}
          onChange={change}
          issues={contents.issues}
          stacks={stacks.data ?? []}
          errors={titleMissing && !values.title.trim() ? { title: ['Give it a title.'] } : errors}
          onStepsBusy={files.setStepsBusy}
          onActualBusy={files.setActualBusy}
        />
      </Panel>
      <Panel title="Files" testId={`${TEST_ID}.Files`}>
        {result && result.attachments.length > 0 && (
          <div className="mb-2 flex flex-col gap-2">
            <p className="m-0 text-[11.5px] text-ink-3">From the test result, which the finding cites:</p>
            {result.attachments.map((file) => (
              <AttachmentView key={file.id} attachment={file} alt={file.filename} />
            ))}
          </div>
        )}
        <DraftFiles
          projectId={projectId}
          drafts={files.drafts}
          onChange={files.setDrafts}
          onBusyChange={files.setFilesBusy}
        />
      </Panel>
      <Failure error={create.error} />
      <Button
        type="submit"
        variant="primary"
        className="self-start"
        disabled={reason !== undefined || files.busy || create.isPending}
        title={reason}
        aria-busy={create.isPending}
        data-testid={`${TEST_ID}.SaveButton`}
      >
        {create.isPending ? 'Saving…' : 'Save finding'}
      </Button>
    </form>
  );
}
