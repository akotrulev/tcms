/**
 * Plan 045, S4 — the record of one runbook run: who ran what, on which build, each issue's outcome, each
 * test's result with its files, the assumptions, the deviations and what was left behind.
 *
 * A running run is read again every ten seconds. A person confirms or corrects an assumption and removes
 * a file only while the release is cut; a closed release's run is read-only.
 */
import { Link as RouterLink, useParams } from 'react-router-dom';
import { useReleaseContents, useRunbookRun } from '../../api/queries';
import type { ReleaseContents, RunbookRun, RunIssue } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { PageHeader, Panel } from '../../components/PageHeader';
import { Badge, Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import {
  checkedSurfaceLabels,
  runbookRunStatusLabels,
  runWaitingReasonLabels,
} from '../../lib/labels';
import { IssueFindings } from './IssueFindings';
import { packPath } from './packView';
import { RunAssumptions } from './RunAssumptions';
import { OutcomeMark } from './RunMarks';
import { RunResults } from './RunResults';

const TEST_ID = 'Run';

export function RunPage() {
  const { projectId = '', releaseId = '', runId = '' } = useParams();
  const run = useRunbookRun(releaseId, runId);
  const contents = useReleaseContents(releaseId);

  const data = run.data;
  const areaName = data && contents.data ? nameOfArea(contents.data, data.areaId) : undefined;
  const title = data && areaName ? `Run ${data.number}: ${areaName}` : 'Run';

  return (
    <div>
      <PageHeader
        testId={`${TEST_ID}.Header`}
        title={title}
        documentTitle={title}
        subtitle={
          data && contents.data
            ? `${contents.data.stackName} ${contents.data.version} · part ${data.part}`
            : undefined
        }
        meta={data && <Badge tone="plain">{runbookRunStatusLabels[data.status]}</Badge>}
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
            {data && (
              <Button size="sm" asChild>
                <RouterLink
                  to={packPath(projectId, releaseId, data)}
                  data-testid={`${TEST_ID}.PackLink`}
                >
                  What to check
                </RouterLink>
              </Button>
            )}
          </>
        }
      />

      <DataRegion
        testId={`${TEST_ID}.Content`}
        state={{
          data: data && contents.data ? { run: data, contents: contents.data } : undefined,
          isPending: run.isPending || contents.isPending,
          isError: run.isError || contents.isError,
          error: run.error ?? contents.error,
          isFetching: run.isFetching,
          dataUpdatedAt: run.dataUpdatedAt,
          refetch: () => {
            void run.refetch();
            void contents.refetch();
          },
        }}
      >
        {(loaded) => (
          <RunRecord
            projectId={projectId}
            releaseId={releaseId}
            run={loaded.run}
            contents={loaded.contents}
          />
        )}
      </DataRegion>
    </div>
  );
}

/** An area the release no longer lists reads as "No area", as on the release page. */
function nameOfArea(contents: ReleaseContents, areaId: string | null): string {
  return contents.areas.find((area) => area.id === areaId)?.name ?? 'No area';
}

function RunRecord({
  projectId,
  releaseId,
  run,
  contents,
}: {
  projectId: string;
  releaseId: string;
  run: RunbookRun;
  contents: ReleaseContents;
}) {
  const editable = contents.status === 'CUT';

  return (
    <div className="mt-3 mb-4 flex flex-col gap-3">
      {run.status === 'RUNNING' && (
        <Banner tone="neutral" data-testid={`${TEST_ID}.RunningBanner`}>
          <span role="status">Still running. This page refreshes every 10 seconds.</span>
        </Banner>
      )}
      {run.status === 'ABANDONED' && (
        <Banner tone="warn" data-testid={`${TEST_ID}.AbandonedBanner`}>
          <span>
            Abandoned: a newer run of the part was started, or the release closed, before this one was
            finished.
          </span>
        </Banner>
      )}
      {contents.status === 'CLOSED' && (
        <Banner tone="neutral" data-testid={`${TEST_ID}.ClosedBanner`}>
          <span>The release is closed, so this record is read only.</span>
        </Banner>
      )}

      <Facts run={run} areaName={nameOfArea(contents, run.areaId)} />
      <Issues run={run} />
      <RunResults projectId={projectId} releaseId={releaseId} run={run} editable={editable} />
      <Panel title="Findings">
        {run.findings.length === 0 ? (
          <p className="m-0 text-[12.5px] text-ink-3">None recorded.</p>
        ) : (
          <IssueFindings projectId={projectId} findings={run.findings} testId={`${TEST_ID}.Findings`} />
        )}
      </Panel>
      <RunAssumptions releaseId={releaseId} run={run} editable={editable} />

      <Panel title="Deviations">
        {run.deviations.length === 0 ? (
          <p className="m-0 text-[12.5px] text-ink-3">None reported.</p>
        ) : (
          <ul className="m-0 flex list-none flex-col gap-1.5 p-0 text-[12.5px] text-ink-2">
            {run.deviations.map((deviation) => (
              <li key={`${deviation.what}\n${deviation.why}`}>
                <span className="text-ink">{deviation.what}</span>
                <span className="block text-ink-3">{`Why: ${deviation.why}`}</span>
              </li>
            ))}
          </ul>
        )}
      </Panel>

      <Panel title="Left on the environment">
        <p className="m-0 whitespace-pre-wrap text-[12.5px] text-ink-2">
          {run.leftBehind ?? 'Nothing reported.'}
        </p>
      </Panel>
    </div>
  );
}

function Facts({ run, areaName }: { run: RunbookRun; areaName: string }) {
  const facts = [
    ['Area', `${areaName}, part ${run.part}`],
    ['Run', `Run ${run.number}, ${runbookRunStatusLabels[run.status].toLowerCase()}`],
    ['Started by', run.startedBy.displayName],
    ['Assistant', run.assistant ?? 'Not named'],
    ['Build', run.build],
    ['Environment', run.environment],
    ['Started', formatDateTime(run.startedAt)],
    ['Finished', run.finishedAt ? formatDateTime(run.finishedAt) : 'Not finished'],
  ];

  return (
    <dl
      className="m-0 grid gap-x-4 gap-y-2 rounded-xl border border-line bg-panel px-4 py-3 text-[12.5px] sm:grid-cols-2 lg:grid-cols-4"
      data-testid={`${TEST_ID}.Facts`}
    >
      {facts.map(([term, value]) => (
        <div key={term}>
          <dt className="text-[11.5px] text-ink-3">{term}</dt>
          <dd className="m-0 break-words text-ink">{value}</dd>
        </div>
      ))}
    </dl>
  );
}

const NO_ISSUES = {
  RUNNING: 'Outcomes are worked out when the run finishes.',
  ABANDONED: 'An abandoned run reports no outcome.',
  FINISHED: 'The run reported on no issue.',
} as const;

function Issues({ run }: { run: RunbookRun }) {
  return (
    <Panel title="Issues">
      {run.issues.length === 0 ? (
        <p className="m-0 text-[12.5px] text-ink-3">{NO_ISSUES[run.status]}</p>
      ) : (
        <ul
          className="m-0 flex list-none flex-col gap-2 p-0 text-[12.5px] text-ink-2"
          data-testid={`${TEST_ID}.Issues`}
        >
          {run.issues.map((issue) => (
            <li key={issue.key} className="flex flex-col gap-0.5">
              <p className="m-0 flex flex-wrap items-center gap-x-2">
                <RouterLink
                  to={`/issues/${encodeURIComponent(issue.key)}`}
                  data-testid={`${TEST_ID}.IssueLink`}
                  className="font-mono text-[12px] text-steel no-underline hover:underline"
                >
                  {issue.key}
                </RouterLink>
                <span className="text-ink">{issue.title}</span>
                <OutcomeMark outcome={issue.result} />
                {issue.checked && (
                  <span className="text-[11.5px] text-ink-3">
                    {checkedSurfaceLabels[issue.checked]}
                  </span>
                )}
                <span className="text-[11.5px] text-ink-3">{whatBecameOf(issue)}</span>
              </p>
              {issue.note && <p className="m-0">{issue.note}</p>}
              {issue.notRun.length > 0 && (
                <p className="m-0">{`Not run: ${issue.notRun.join('; ')}`}</p>
              )}
            </li>
          ))}
        </ul>
      )}
    </Panel>
  );
}

/** Recorded as a verdict, held for a person, or neither because the issue already read so. */
function whatBecameOf({ recorded, waiting, resolved }: RunIssue): string {
  if (recorded) return 'Recorded';
  if (!waiting) return 'No new verdict';
  return resolved
    ? `Was waiting (${runWaitingReasonLabels[waiting]}), answered since`
    : `Waiting for your check: ${runWaitingReasonLabels[waiting]}`;
}
