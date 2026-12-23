/**
 * Plan 045, S2 — **From run n** in the verdict drawer: the outcome, why it waits, each check's tests
 * with what was seen and their files, and **Use this result**.
 */
import { Link as RouterLink } from 'react-router-dom';
import { useRunbookRun } from '../../api/queries';
import type { ReleaseIssue, RunIssueResult, RunWaitingReason } from '../../api/types';
import { AttachmentView } from '../../components/AttachmentView';
import { DataRegion } from '../../components/DataRegion';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { checkedSurfaceLabels, runWaitingReasonLabels } from '../../lib/labels';
import { runPath } from '../../lib/runbookPaths';
import { OutcomeMark } from './RunMarks';
import { noteFromRun, reportedChecks } from './runReport';

const TEST_ID = 'Verdict';

/** What a verdict takes from a run. What was looked at is never among it: only the person knows. */
export interface FromRun {
  runId: string;
  result: RunIssueResult;
  note: string;
}

export function RunPanel({
  projectId,
  releaseId,
  issue,
  onUse,
}: {
  projectId: string;
  releaseId: string;
  issue: ReleaseIssue;
  onUse: (from: FromRun) => void;
}) {
  const mark = issue.run;
  if (!mark) return null;
  /* A story's tasks count for the story. */
  const keys = [issue.key, ...issue.tasks.map((task) => task.key)];

  return (
    <section
      aria-label="From the run"
      className="flex flex-col gap-3 rounded-lg border border-line px-3 py-2"
      data-testid={`${TEST_ID}.RunPanel`}
    >
      <RunReport
        releaseId={releaseId}
        runId={mark.runId}
        number={mark.number}
        issueKeys={keys}
        waiting={mark.waiting}
        onUse={onUse}
        testId={`${TEST_ID}.Run`}
        useTestId={`${TEST_ID}.UseRunButton`}
        runLink={{
          to: runPath(projectId, releaseId, mark.runId),
          testId: `${TEST_ID}.RunLink`,
        }}
      />
      {/* A failure that waits is not answered by a later run: both runs are shown. */}
      {mark.failedRun && (
        <RunReport
          releaseId={releaseId}
          runId={mark.failedRun.runId}
          number={mark.failedRun.number}
          issueKeys={keys}
          waiting={null}
          onUse={onUse}
          testId={`${TEST_ID}.FailedRun`}
          useTestId={`${TEST_ID}.UseFailedRunButton`}
          runLink={{
            to: runPath(projectId, releaseId, mark.failedRun.runId),
            testId: `${TEST_ID}.FailedRunLink`,
          }}
        />
      )}
    </section>
  );
}

function RunReport({
  releaseId,
  runId,
  number,
  issueKeys,
  waiting,
  onUse,
  testId,
  useTestId,
  runLink,
}: {
  releaseId: string;
  runId: string;
  number: number;
  /** The issue's own key first, then its tasks'. */
  issueKeys: readonly string[];
  waiting: RunWaitingReason | null;
  onUse: (from: FromRun) => void;
  testId: string;
  useTestId: string;
  runLink: { to: string; testId: string };
}) {
  const run = useRunbookRun(releaseId, runId);

  return (
    <div>
      <h3 className="m-0 mb-1 text-[12.5px] font-semibold text-ink">
        <RouterLink to={runLink.to} className="text-steel underline" data-testid={runLink.testId}>
          {`From run ${number}`}
        </RouterLink>
      </h3>
      <DataRegion
        testId={`${testId}Region`}
        state={{ ...run, refetch: () => void run.refetch() }}
      >
        {(loaded) => {
          const issue = loaded.issues.find((reported) => reported.key === issueKeys[0]);
          const results = loaded.results.filter((result) =>
            result.carries.some((carried) => issueKeys.includes(carried.issueKey)),
          );
          return (
            <div className="flex flex-col gap-2 text-[12.5px] text-ink-2">
              <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
                {issue && <OutcomeMark outcome={issue.result} />}
                <span>{`by ${loaded.startedBy.displayName}’s assistant`}</span>
                <span>{`${loaded.build} on ${loaded.environment}`}</span>
                <span>{formatDateTime(loaded.finishedAt ?? loaded.startedAt)}</span>
              </p>
              {waiting && (
                <p className="m-0">{`Waiting for your check: ${runWaitingReasonLabels[waiting]}`}</p>
              )}
              {issue?.note && <p className="m-0">{issue.note}</p>}
              {issue && issue.notRun.length > 0 && (
                <p className="m-0">{`Not run: ${issue.notRun.join('; ')}`}</p>
              )}
              <ul className="m-0 flex list-none flex-col gap-2 p-0">
                {reportedChecks(results, issueKeys).map((checks) => (
                  <li key={checks.id} className="border-t border-line pt-2">
                    {checks.lines.map((line) => (
                      <p key={line.id} className="m-0 text-ink">
                        {line.text}
                      </p>
                    ))}
                    <ul className="m-0 mt-1 flex list-none flex-col gap-1.5 pl-3">
                      {checks.results.map((result) => (
                        <li key={result.testId}>
                          <p className="m-0 flex flex-wrap items-center gap-x-2">
                            <span className="font-mono text-[12px]">{result.key}</span>
                            <span>{result.title}</span>
                            <OutcomeMark outcome={result.outcome} />
                            {result.checked && (
                              <span className="text-[11.5px] text-ink-3">
                                {checkedSurfaceLabels[result.checked]}
                              </span>
                            )}
                          </p>
                          <p className="m-0 whitespace-pre-wrap">{result.observed}</p>
                          {result.attachments.map((file) => (
                            <AttachmentView key={file.id} attachment={file} alt={file.filename} />
                          ))}
                        </li>
                      ))}
                    </ul>
                  </li>
                ))}
              </ul>
              {issue && (
                <Button
                  size="sm"
                  className="self-start"
                  aria-label={`Use this result of run ${number}`}
                  onClick={() =>
                    onUse({
                      runId,
                      result: issue.result,
                      note: noteFromRun(loaded, issue, results),
                    })
                  }
                  data-testid={useTestId}
                >
                  Use this result
                </Button>
              )}
            </div>
          );
        }}
      </DataRegion>
    </div>
  );
}
