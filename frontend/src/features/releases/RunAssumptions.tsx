/**
 * Plan 045, S4 — what a run assumed. Each is unconfirmed until a signed-in person confirms it, or
 * corrects it with a ruling that stands beside it.
 */
import { useRef, useState } from 'react';
import { useConfirmRunAssumption } from '../../api/queries';
import type { RunAssumption, RunbookRun } from '../../api/types';
import { useUnsavedWork } from '../../auth/useSessionRecovery';
import { Panel } from '../../components/PageHeader';
import { Button, Textarea } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { refusalText } from '../../lib/refusalText';
import { useFocusOnClose } from './useFocusOnClose';

const TEST_ID = 'Run';
/** The contract's limit on a ruling. */
const RULING_LIMIT = 500;

export function RunAssumptions({
  releaseId,
  run,
  editable,
}: {
  releaseId: string;
  run: RunbookRun;
  editable: boolean;
}) {
  return (
    <Panel title="Assumptions">
      {run.assumptions.length === 0 ? (
        <p className="m-0 text-[12.5px] text-ink-3">The run assumed nothing.</p>
      ) : (
        <ul
          className="m-0 flex list-none flex-col gap-3 p-0 text-[12.5px] text-ink-2"
          data-testid={`${TEST_ID}.Assumptions`}
        >
          {run.assumptions.map((assumption) => (
            <Assumption
              key={assumption.id}
              releaseId={releaseId}
              runId={run.id}
              assumption={assumption}
              editable={editable}
            />
          ))}
        </ul>
      )}
    </Panel>
  );
}

function Assumption({
  releaseId,
  runId,
  assumption,
  editable,
}: {
  releaseId: string;
  runId: string;
  assumption: RunAssumption;
  editable: boolean;
}) {
  const save = useConfirmRunAssumption(releaseId, runId);
  /* Null while no ruling is being typed. */
  const [ruling, setRuling] = useState<string | null>(null);
  const correct = useFocusOnClose(ruling !== null);
  const row = useRef<HTMLLIElement>(null);
  useUnsavedWork(ruling !== null && ruling.trim() !== '', 'a ruling on an assumption');
  const { id, issueKey, question, assumed, answer, confirmedAt, confirmedBy, correction } =
    assumption;
  const about = issueKey ? `${issueKey}: ${question}` : question;

  return (
    <li ref={row} tabIndex={-1} className="flex flex-col gap-1">
      <p className="m-0 text-ink">
        {issueKey && <span className="mr-2 font-mono text-[12px] text-ink-3">{issueKey}</span>}
        {question}
      </p>
      <p className="m-0">{`Assumed: ${assumed}`}</p>
      {answer && <p className="m-0">{`The tester answered: ${answer}`}</p>}
      {correction && <p className="m-0 font-semibold text-ink">{`Ruling: ${correction}`}</p>}
      <p className="m-0 text-[11.5px] text-ink-3">
        {confirmedAt
          ? `${correction ? 'Corrected' : 'Confirmed'} by ${confirmedBy?.displayName ?? 'a person'}, ${formatDateTime(confirmedAt)}`
          : 'Unconfirmed'}
      </p>

      {editable && ruling === null && (
        <div className="flex gap-2">
          {!confirmedAt && (
            <Button
              size="sm"
              aria-label={`Confirm: ${about}`}
              disabled={save.isPending}
              onClick={() => {
                /* The button leaves with the confirmation: the row keeps the reader's place. */
                row.current?.focus();
                save.mutate({ assumptionId: id, input: {} });
              }}
              data-testid={`${TEST_ID}.ConfirmButton`}
            >
              Confirm
            </Button>
          )}
          <Button
            ref={correct}
            size="sm"
            variant="quiet"
            aria-label={`Correct: ${about}`}
            disabled={save.isPending}
            onClick={() => setRuling(correction ?? '')}
            data-testid={`${TEST_ID}.CorrectButton`}
          >
            Correct
          </Button>
        </div>
      )}
      {editable && ruling !== null && (
        <form
          className="flex flex-col gap-2"
          onSubmit={(event) => {
            event.preventDefault();
            save.mutate(
              { assumptionId: id, input: { correction: ruling.trim() } },
              { onSuccess: () => setRuling(null) },
            );
          }}
        >
          <Textarea
            autoFocus
            aria-label={`Your ruling: ${about}`}
            maxLength={RULING_LIMIT}
            value={ruling}
            onChange={(event) => setRuling(event.target.value)}
            data-testid={`${TEST_ID}.RulingInput`}
          />
          <div className="flex gap-2">
            <Button
              size="sm"
              type="submit"
              disabled={save.isPending || ruling.trim() === ''}
              aria-busy={save.isPending}
              data-testid={`${TEST_ID}.SaveRulingButton`}
            >
              Save ruling
            </Button>
            <Button
              size="sm"
              variant="quiet"
              onClick={() => {
                setRuling(null);
                save.reset();
              }}
              data-testid={`${TEST_ID}.CancelRulingButton`}
            >
              Cancel
            </Button>
          </div>
        </form>
      )}
      {save.isError && (
        <p role="alert" className="m-0 text-[color:var(--color-failed)]">
          {refusalText(save.error)}
        </p>
      )}
    </li>
  );
}
