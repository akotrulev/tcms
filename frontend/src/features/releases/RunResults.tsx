/** Plan 045, S4 — each test of a run with its result and files, and **Remove** for who may. */
import { useRef } from 'react';
import { useRemoveRunFile } from '../../api/queries';
import type { RunbookRun, RunResult } from '../../api/types';
import { Panel } from '../../components/PageHeader';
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
}: {
  projectId: string;
  result: RunResult;
  /** Absent on a closed release. */
  remove?: (attachmentId: string) => Promise<unknown>;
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
    </RunResultView>
  );
}
