/**
 * Plan 045, S5 — the earlier texts of a test or of the notes, newest first, read when opened. Restoring
 * is a save of an earlier text over the current one.
 */
import { useState } from 'react';
import { useRunbookRevisions } from '../../api/queries';
import type { RunbookRevision } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { MarkdownText } from '../../components/MarkdownText';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';

const TEST_ID = 'Runbook';

export interface HistoryProps {
  projectId: string;
  areaId: string | null;
  /** Null for the notes. */
  testId: string | null;
  /** What this history is of, as the buttons name it: "T1", "the notes". */
  of: string;
  currentRevisionId: string;
  onRestore: (revision: RunbookRevision) => Promise<unknown>;
  locator: string;
}

export function History({ of, locator, ...list }: HistoryProps) {
  const [open, setOpen] = useState(false);

  return (
    <div className="flex flex-col gap-2">
      <Button
        size="sm"
        variant="quiet"
        className="self-start"
        aria-label={`History of ${of}`}
        aria-expanded={open}
        onClick={() => setOpen((shown) => !shown)}
        data-testid={locator}
      >
        History
      </Button>
      {open && <Revisions {...list} />}
    </div>
  );
}

function Revisions({
  projectId,
  areaId,
  testId,
  currentRevisionId,
  onRestore,
}: Omit<HistoryProps, 'of' | 'locator'>) {
  const revisions = useRunbookRevisions(projectId, areaId, testId);
  const [restoring, setRestoring] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);

  const restore = async (revision: RunbookRevision) => {
    setRestoring(revision.id);
    setRefusal(null);
    try {
      await onRestore(revision);
    } catch (error) {
      setRefusal(refusalText(error));
    } finally {
      setRestoring(null);
    }
  };

  return (
    <>
      {refusal && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          {refusal}
        </p>
      )}
      <DataRegion
        testId={`${TEST_ID}.Revisions`}
        state={{ ...revisions, refetch: () => void revisions.refetch() }}
        isEmpty={(rows) => rows.length === 0}
        empty={{ title: 'No earlier text' }}
      >
        {(rows) => (
          <ol className="m-0 flex list-none flex-col gap-3 border-l border-line p-0 pl-3">
            {rows.map((revision) => {
              const written = formatDateTime(revision.writtenAt);
              return (
                <li key={revision.id} className="flex flex-col gap-1">
                  <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
                    <span>
                      {revision.byAssistant
                        ? `${revision.writtenBy.displayName}’s assistant`
                        : revision.writtenBy.displayName}
                    </span>
                    <span>{written}</span>
                    {revision.id === currentRevisionId && <strong>Current</strong>}
                  </p>
                  {revision.title !== null && (
                    <p className="m-0 text-[12.5px] text-ink">{revision.title}</p>
                  )}
                  <MarkdownText text={revision.body} attachments={[]} />
                  {revision.id !== currentRevisionId && (
                    <Button
                      size="sm"
                      className="self-start"
                      aria-label={`Restore this text of ${written}`}
                      disabled={restoring !== null}
                      onClick={() => void restore(revision)}
                      data-testid={`${TEST_ID}.RestoreButton`}
                    >
                      Restore this text
                    </Button>
                  )}
                </li>
              );
            })}
          </ol>
        )}
      </DataRegion>
    </>
  );
}
