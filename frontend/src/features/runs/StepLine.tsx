import { Check, X } from 'lucide-react';
import type { CaseStatus, StatusKind, StepKeyword, StepResult } from '../../api/types';
import { Badge, ProcedureLine, type BadgeTone, type ProcedureKeyword } from '../../components/kit';
import { cn } from '../../lib/cn';
import { statusLabels } from '../../lib/labels';
import { StepDataView } from '../cases/StepDataCell';
import { StepEvidence } from './StepEvidence';
import { STEP_VERDICT_KEYS, VERDICT_KINDS } from './verdicts';

const KEYWORD = {
  GIVEN: 'given',
  WHEN: 'when',
  THEN: 'then',
  AND: 'and',
  BUT: 'but',
} as const satisfies Record<StepKeyword, ProcedureKeyword>;

/** Every status kind's badge tone. `satisfies` so a new kind in the contract is a compile error
 *  here rather than a silently grey badge. */
const BADGE_TONE = {
  PASSED: 'passed',
  FAILED: 'failed',
  BLOCKED: 'blocked',
  SKIPPED: 'skipped',
  RETEST: 'retest',
  UNTESTED: 'untested',
  WIP: 'steel',
} as const satisfies Record<StatusKind, BadgeTone>;

/**
 * One line of the procedure, with the verdict gutter the runner adds to it.
 *
 * The keyword and the number stay `kit/ProcedureLine`'s: the component owns the word as well as
 * the hue, and two spellings of *Given* on two screens is the drift design language rule 5 exists
 * to stop. What this adds is the 26px medallion column beside it, which is the whole difference
 * between reading a case and running one.
 */
export function StepLine({
  step,
  index,
  statuses,
  value,
  current,
  frozen,
  onChange,
  projectId,
  runId,
  executionId,
}: {
  step: StepResult;
  index: number;
  statuses: CaseStatus[];
  value: string | null;
  current: boolean;
  frozen: boolean;
  onChange: (statusId: string | null) => void;
  projectId: string;
  runId: string;
  executionId: string;
}) {
  const kind = value ? (statuses.find((s) => s.id === value)?.kind ?? null) : null;
  const failed = kind === 'FAILED';

  return (
    <div
      data-testid="Execution.Steps.Row"
      style={
        current || failed
          ? { boxShadow: `inset 2px 0 0 var(--color-${failed ? 'failed' : 'steel'})` }
          : undefined
      }
      className={cn(
        'grid grid-cols-[26px_1fr] gap-3 rounded-md py-[7px]',
        // The current step is the only one at full ink, and the ones ahead stay legible — a
        // tester reads ahead to know what is coming, so nothing here is hidden.
        current && '-mx-3 bg-[color-mix(in_oklab,var(--color-steel)_12%,transparent)] px-3',
        failed && 'bg-[color-mix(in_oklab,var(--color-failed)_8%,transparent)]',
        !current && !kind && 'text-ink-3',
      )}
    >
      <StepMedallion kind={kind} />

      <div className="min-w-0">
        <ProcedureLine
          line={index + 1}
          keyword={step.keyword ? KEYWORD[step.keyword] : undefined}
          keywordTestId="Execution.Steps.Row.Keyword"
          className="py-0"
        >
          <span data-testid="Execution.Steps.Row.Action">{step.action}</span>
          {/*
            The two block arguments, from the PINNED snapshot like every other authored field on
            this row. `StepDataView` is the case detail's renderer — one component, because the
            tester and the author must read the same table, and a version written before §255 has
            neither key and renders nothing.
          */}
          <StepDataView
            docString={step.docString}
            dataTable={step.dataTable}
            testId="Execution.Steps.Row.Data"
          />
          {step.testData && (
            <span className="mt-0.5 block font-mono text-[12px] text-ink-4">{step.testData}</span>
          )}
          {step.expectedResult && (
            <span className="mt-0.5 block text-[13px] text-ink-3" data-testid="Execution.Steps.Row.Expected">
              {'→ '}
              {step.expectedResult}
            </span>
          )}
        </ProcedureLine>

        {/* The marks and the evidence sit BELOW the line rather than inside it: `ProcedureLine`'s
            body is a `<span>`, and a control column nested in one is markup a browser is entitled
            to reparent. `pl-10` is the component's own 26px gutter plus its gap, so the two align. */}
        <div className="mt-1.5 pl-10">
          <div className="flex flex-wrap items-center gap-1.5">
            {VERDICT_KINDS.map((verdict) => {
              const status = statuses.find((s) => s.kind === verdict);
              if (!status) return null;
              const selected = value === status.id;
              const key = Object.entries(STEP_VERDICT_KEYS).find(([, k]) => k === verdict)?.[0];
              return (
                <button
                  key={verdict}
                  type="button"
                  // Clicking the selected result again clears it — otherwise a mis-click is
                  // unrecoverable without reloading.
                  onClick={() => onChange(selected ? null : status.id)}
                  aria-pressed={selected}
                  aria-label={`Mark step ${index + 1} as ${statusLabels[verdict]}`}
                  title={statusLabels[verdict]}
                  disabled={frozen}
                  data-testid={`Execution.Steps.Row.Mark.${verdict}`}
                  style={
                    selected
                      ? {
                          color: `var(--color-${verdict.toLowerCase()})`,
                          borderColor: `var(--color-${verdict.toLowerCase()})`,
                          backgroundColor: `color-mix(in oklab, var(--color-${verdict.toLowerCase()}) 12%, transparent)`,
                        }
                      : undefined
                  }
                  className={cn(
                    // A fixed square rather than text-sized padding: four marks per step,
                    // fifteen steps, and a ragged right edge makes the column unscannable — the
                    // tester is aiming down it, not reading it.
                    'grid h-6 w-[30px] cursor-pointer place-items-center rounded-sm border',
                    'border-line font-mono text-[11px] font-semibold text-ink-3',
                    'hover:border-line-strong hover:text-ink',
                    'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]',
                    'disabled:cursor-not-allowed disabled:opacity-45',
                  )}
                >
                  {/*
                    The initial, not `statusLabels[kind].slice(0, 4)` — which rendered "Bloc", a
                    word that is not a word, four times per step row. Derived from the shared label
                    rather than a second map (`test-ids` rule 7's reasoning applies to display
                    too): a renamed status renames its key with it. The `title` and the
                    `aria-label` carry the full label, so the letter is never the only thing
                    identifying the button.
                  */}
                  {statusLabels[verdict].charAt(0)}
                  {/* The number key, printed on the control it drives, and only on the step it
                      would act on — a digit on every row would name four keys that do nothing.
                      `aria-hidden`: the button's `aria-label` is its whole accessible name, so a
                      bare digit inside it would be read out as part of the label or not at all. */}
                  {current && key && (
                    <span aria-hidden className="ml-1 text-[10px] font-normal text-ink-4">
                      {key}
                    </span>
                  )}
                </button>
              );
            })}
            {kind && (
              <Badge tone={BADGE_TONE[kind]} data-testid={`Execution.Step.${index + 1}.Verdict`}>
                {statusLabels[kind]}
              </Badge>
            )}
          </div>

          {step.stepId && (
            <StepEvidence
              projectId={projectId}
              runId={runId}
              executionId={executionId}
              stepId={step.stepId}
              evidence={step.evidence ?? []}
              // The SERVER's recorded verdict, never the local mark: `value` is unsaved until
              // Submit, and the attach endpoint resolves the step against `step_outcome`.
              recorded={step.statusId != null}
              frozen={frozen}
            />
          )}
        </div>
      </div>
    </div>
  );
}

/** The render's `.vm` — a tick for a pass, a cross for a failure, the status initial for the two
 *  that have no glyph, and an empty ring for a step nobody has reached. */
function StepMedallion({ kind }: { kind: StatusKind | null }) {
  const tone = kind === 'PASSED' || kind === 'FAILED' ? `var(--color-${kind.toLowerCase()})` : undefined;

  return (
    <span
      aria-hidden
      style={
        tone
          ? {
              color: tone,
              borderColor: `color-mix(in oklab, ${tone} 42%, transparent)`,
              backgroundColor: `color-mix(in oklab, ${tone} 12%, transparent)`,
            }
          : undefined
      }
      className="mt-[5px] grid size-5 place-items-center rounded-full border border-line-strong font-mono text-[10px] text-ink-4"
    >
      {kind === 'PASSED' ? (
        <Check className="size-2.5" strokeWidth={3} />
      ) : kind === 'FAILED' ? (
        <X className="size-2.5" strokeWidth={3} />
      ) : (
        kind && statusLabels[kind].charAt(0)
      )}
    </span>
  );
}
