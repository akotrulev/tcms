/**
 * Plan 045, S4 — each test of a run with its result and files, and **Remove** for who may. A failed one
 * offers **Write finding** while the release is cut (plan 046).
 */
import { useRef } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useRemoveRunFile } from '../../api/queries';
import type { RunbookRun, RunResult } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { findingPath } from '../../lib/findingPaths';
import { FileRemoveButton } from '../tracker/RemoveFileButton';
import { RunResultView } from './RunResultView';

const TEST_ID = 'Run';

export function RunResults({
  projectId,
  releaseId,
  run,
  editable,
}: {
  projectId: string;
  releaseId: string;
  run: RunbookRun;
  editable: boolean;
}) {
  const remove = useRemoveRunFile(releaseId, run.id);
  const gate = useCan(projectId);
  const findingOf = (result: RunResult) =>
    editable && !gate.pending && result.outcome === 'FAILED'
      ? {
          to: `${findingPath(projectId, releaseId, 'new')}?${new URLSearchParams({ runId: run.id, testId: result.testId })}`,
          disabledReason: gate.reason('project:contribute'),
        }
      : undefined;

  return (
    <Panel title="Tests">
      {run.results.length === 0 ? (
        <p className="m-0 text-[12.5px] text-ink-3">No result yet.</p>
      ) : (
        <ul
          className="m-0 flex list-none flex-col gap-3 p-0 text-[12.5px] text-ink-2"
          data-testid={`${TEST_ID}.Results`}
        >
          {run.results.map((result) => (
            <Result
              key={result.testId}
              projectId={projectId}
              result={result}
              remove={editable ? remove.mutateAsync : undefined}
              finding={findingOf(result)}
            />
          ))}
        </ul>
      )}
    </Panel>
  );
}

function Result({
  projectId,
  result,
  remove,
  finding,
}: {
  projectId: string;
  result: RunResult;
  /** Absent on a closed release. */
  remove?: (attachmentId: string) => Promise<unknown>;
  /** Where a finding is written from this result, where one is offered. */
  finding?: { to: string; disabledReason: string | undefined };
}) {
  const row = useRef<HTMLLIElement>(null);

  return (
    <RunResultView
      ref={row}
      result={result}
      testId={TEST_ID}
      fileActions={
        remove &&
        ((attachment) => (
          <FileRemoveButton
            projectId={projectId}
            attachment={attachment}
            testId={`${TEST_ID}.RemoveFileButton`}
            afterRemove={row}
            remove={remove}
            consequence="The file is deleted for everyone, from every issue this test carries."
          />
        ))
      }
    >
      {result.carries.length > 0 && (
        <ul
          aria-label={`Carried by ${result.key}`}
          className="m-0 list-none p-0 text-[11.5px] text-ink-3"
        >
          {result.carries.map((carried) => (
            <li key={`${carried.issueKey}:${carried.checkId ?? ''}`}>
              {`${carried.issueKey}: ${carried.checkText ?? 'the issue as a whole'}`}
            </li>
          ))}
        </ul>
      )}
      {finding && <WriteFinding {...finding} testKey={result.key} />}
    </RunResultView>
  );
}

function WriteFinding({
  to,
  disabledReason,
  testKey,
}: {
  to: string;
  disabledReason: string | undefined;
  testKey: string;
}) {
  const label = `Write finding for ${testKey}`;

  return disabledReason ? (
    <Button
      size="sm"
      className="self-start"
      disabled
      title={disabledReason}
      aria-label={label}
      data-testid={`${TEST_ID}.WriteFindingButton`}
    >
      Write finding
    </Button>
  ) : (
    <Button size="sm" className="self-start" asChild>
      <RouterLink to={to} aria-label={label} data-testid={`${TEST_ID}.WriteFindingButton`}>
        Write finding
      </RouterLink>
    </Button>
  );
}
