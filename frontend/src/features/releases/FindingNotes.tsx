/** Plan 046, S3 — the notes: added in any state, never edited, one may name a later run that saw it again. */
import { useState, type FormEvent } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useAddFindingNote, useRunbookRuns } from '../../api/queries';
import type { Finding, RunbookRun } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { Textarea } from '../../components/ui/textarea';
import { formatDateTime } from '../../lib/format';
import { runPath } from '../../lib/runbookPaths';
import { findingRefusal } from './findingReport';
import { Field } from './FindingReportForm';

const TEST_ID = 'Finding';

export function FindingNotes({
  projectId,
  releaseId,
  finding,
  run,
  disabledReason,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  /** The finding's run, which says which part its later runs are of. */
  run: RunbookRun | undefined;
  disabledReason: string | undefined;
}) {
  const [body, setBody] = useState('');
  const [runId, setRunId] = useState('');
  const add = useAddFindingNote(projectId, releaseId, finding.id);
  const runs = useRunbookRuns(releaseId, run?.areaId ?? null, run?.part ?? 1, {
    enabled: run !== undefined,
  });
  const later = (runs.data ?? []).filter((other) => other.number > finding.runNumber);
  useUnsavedWork(body.trim() !== '', 'a finding note');

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!body.trim()) return;
    add.mutate(
      { body: body.trim(), runId: runId || null },
      {
        onSuccess: () => {
          setBody('');
          setRunId('');
        },
      },
    );
  };

  return (
    <Panel title="Notes" testId={`${TEST_ID}.Notes`}>
      <div className="flex flex-col gap-3 text-[12.5px] text-ink-2">
        {finding.notes.length === 0 ? (
          <p className="m-0 text-ink-3">No note yet.</p>
        ) : (
          <ol className="m-0 flex list-none flex-col gap-3 p-0">
            {finding.notes.map((note) => (
              <li key={note.id} className="flex flex-col gap-1" data-testid={`${TEST_ID}.Note`}>
                <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
                  <strong className="text-ink">{note.createdBy.displayName}</strong>
                  {note.byAssistant && <span>with an assistant</span>}
                  <span>{formatDateTime(note.createdAt)}</span>
                  {note.runId && (
                    <RouterLink
                      to={runPath(projectId, releaseId, note.runId)}
                      data-testid={`${TEST_ID}.NoteRunLink`}
                      className="text-steel no-underline hover:underline"
                    >
                      {`Seen again in run ${note.runNumber}`}
                    </RouterLink>
                  )}
                </p>
                <MarkdownText text={note.body} attachments={finding.attachments} />
              </li>
            ))}
          </ol>
        )}

        <form noValidate onSubmit={submit} className="flex flex-col gap-2">
          <Field label="Note">
            {(control) => (
              <Textarea
                {...control}
                maxLength={10000}
                value={body}
                onChange={(event) => setBody(event.target.value)}
                data-testid={`${TEST_ID}.NoteEditor`}
              />
            )}
          </Field>
          {later.length > 0 && (
            <Field label="Seen again in">
              {(control) => (
                <NativeSelect
                  {...control}
                  className="w-auto self-start"
                  value={runId}
                  onChange={(event) => setRunId(event.target.value)}
                  data-testid={`${TEST_ID}.NoteRunSelect`}
                >
                  <option value="">No later run</option>
                  {later.map((other) => (
                    <option key={other.id} value={other.id}>
                      {`Run ${other.number}`}
                    </option>
                  ))}
                </NativeSelect>
              )}
            </Field>
          )}
          {add.error && (
            <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
              {findingRefusal(add.error)}
            </p>
          )}
          <Button
            type="submit"
            size="sm"
            className="self-start"
            disabled={disabledReason !== undefined || !body.trim() || add.isPending}
            title={disabledReason}
            aria-busy={add.isPending}
            data-testid={`${TEST_ID}.AddNoteButton`}
          >
            {add.isPending ? 'Adding…' : 'Add note'}
          </Button>
        </form>
      </div>
    </Panel>
  );
}
