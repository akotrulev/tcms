/**
 * Plan 043, S3 — what marking in production or closing would do, before it is done: what stops it, what
 * has not passed, the needs it would leave behind, and the other releases that could take the step too.
 * Closing also counts the findings still to verify (plan 046), which never stop it.
 * What is sent is what is shown.
 */
import { useState, type ReactNode, type RefObject } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { ApiError } from '../../api/client';
import { useReleaseStep, useStacks, useStepContents } from '../../api/queries';
import type { ReleaseContents, Stack } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import {
  Button,
  Checkbox,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import { findingsPath } from '../../lib/findingPaths';
import { plural } from '../../lib/format';
import { needWhere, stepBlockerLabels, testStateLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { pairId } from './cutNeeds';
import {
  movesAtClose,
  releasesToOffer,
  stepBlockers,
  stepInput,
  unmetAtStep,
  unpassedIssues,
  type OtherRelease,
  type ReleaseStep,
  type StepBlocker,
  type StepNeed,
} from './releaseSteps';

const TEST_ID = 'ReleaseStep';

/** The order the unpassed list is grouped in: what will move first. */
const UNPASSED = ['FAILED', 'RETEST', 'NOT_TESTED', 'TO_TEST'] as const;

const nameOf = ({ stackName, version }: ReleaseContents) => `${stackName} ${version}`;

export function ReleaseStepDialog({
  projectId,
  releaseId,
  step,
  onClose,
  opener,
  fallback,
}: {
  projectId: string;
  releaseId: string;
  step: ReleaseStep;
  onClose: () => void;
  /** Takes the focus back when the dialog closes. */
  opener: HTMLElement | null;
  /** Takes it instead when the step has taken the opener away. */
  fallback?: RefObject<HTMLElement | null>;
}) {
  const [added, setAdded] = useState<string[]>([]);
  /* The pairs the person agreed to leave behind: a different list is not agreed to. */
  const [agreedTo, setAgreedTo] = useState<string | null>(null);
  const [refusal, setRefusal] = useState<string | null>(null);
  const chosen = useStepContents([releaseId, ...added]);
  const stacks = useStacks(projectId);
  const run = useReleaseStep(projectId, releaseId, step);

  const loaded = chosen.flatMap((query) => (query.data ? [query.data] : []));
  const complete = loaded.length === chosen.length;
  const unmet = unmetAtStep(step, loaded);
  const offered = releasesToOffer(step, unmet, new Set([releaseId, ...added]));
  const blocked = loaded.some((contents) => stepBlockers(step, contents).length > 0);
  const signature = unmet.map(({ pair }) => pairId(pair)).join(' ');
  const agreed = agreedTo === signature;
  const primary = chosen[0];
  const shown = primary.data !== undefined && !stacks.isPending;
  const names = loaded.map(nameOf).join(' and ') || 'release';
  const title = step === 'close' ? `Close ${names}` : `Mark ${names} in production`;

  const send = async () => {
    setRefusal(null);
    try {
      await run.mutateAsync(stepInput(loaded, unmet));
      onClose();
    } catch (error) {
      if (
        error instanceof ApiError
        && (error.problemType === 'release-changed' || error.problemType === 'release-needs-unmet')
      ) {
        setAgreedTo(null);
      }
      setRefusal(refusalText(error));
    }
  };

  return (
    <Dialog open onOpenChange={(open) => !open && !run.isPending && onClose()}>
      <DialogContent
        className="flex max-h-[85vh] max-w-xl flex-col gap-3 overflow-y-auto"
        data-testid={`${TEST_ID}.Dialog`}
        onCloseAutoFocus={(event) => {
          event.preventDefault();
          (opener?.isConnected ? opener : fallback?.current)?.focus();
        }}
      >
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>
            {step === 'close'
              ? 'A closed release is read-only, and this cannot be undone.'
              : 'Records who put it in production, and when. You can undo it until the release is closed.'}
          </DialogDescription>
        </DialogHeader>

        {!shown && (
          <DataRegion
            testId={`${TEST_ID}.Content`}
            state={{
              ...primary,
              data: undefined,
              /* Still loading while the stacks are; a failed read of the release stays a failure. */
              isPending: !primary.isError,
              refetch: () => void primary.refetch(),
            }}
          >
            {() => null}
          </DataRegion>
        )}
        {shown && (
          <>
            <Blockers step={step} releases={loaded} />
            <section
              aria-label="Not passed"
              className="flex flex-col gap-2"
              data-testid={`${TEST_ID}.UnpassedList`}
            >
              <Heading>Not passed</Heading>
              {chosen.map((query, index) => (
                <DataRegion
                  key={index === 0 ? releaseId : added[index - 1]}
                  testId={`${TEST_ID}.Release`}
                  state={{ ...query, refetch: () => void query.refetch() }}
                >
                  {(contents) => (
                    <Unpassed
                      step={step}
                      contents={contents}
                      stacks={stacks.data}
                      named={chosen.length > 1}
                    />
                  )}
                </DataRegion>
              ))}
            </section>
            {unmet.length > 0 && <Needs unmet={unmet} />}
            {step === 'close' && <OpenFindings projectId={projectId} releases={loaded} />}
            {offered.length > 0 && (
              <OfferedReleases
                step={step}
                offered={offered}
                disabled={run.isPending}
                onAdd={(id) => setAdded((current) => [...current, id])}
              />
            )}
            {unmet.length > 0 && (
              <label className="flex min-h-6 cursor-pointer items-center gap-2 text-[13px] text-ink">
                <Checkbox
                  checked={agreed}
                  disabled={run.isPending}
                  onCheckedChange={(checked) => setAgreedTo(checked === true ? signature : null)}
                  data-testid={`${TEST_ID}.WithoutNeedsCheckbox`}
                />
                Go on without them
              </label>
            )}
          </>
        )}

        {refusal && (
          <p
            role="alert"
            className="m-0 text-[12.5px] text-[color:var(--color-failed)]"
            data-testid={`${TEST_ID}.Refusal`}
          >
            {refusal}
          </p>
        )}
        <DialogFooter>
          <Button onClick={onClose} disabled={run.isPending} data-testid={`${TEST_ID}.CancelButton`}>
            Cancel
          </Button>
          {shown && (
            <Button
              variant={step === 'close' ? 'danger' : 'primary'}
              disabled={
                !complete
                || chosen.some((query) => query.isFetching)
                || blocked
                || (unmet.length > 0 && !agreed)
                || run.isPending
              }
              onClick={() => void send()}
              data-testid={`${TEST_ID}.ConfirmButton`}
            >
              {run.isPending
                ? 'Working…'
                : step === 'close'
                  ? chosen.length > 1
                    ? 'Close releases'
                    : 'Close release'
                  : 'Mark in production'}
            </Button>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function Heading({ children }: { children: ReactNode }) {
  return <h3 className="m-0 text-[12.5px] font-semibold text-ink">{children}</h3>;
}

/** Why the step cannot be taken at all, release by release. */
function Blockers({
  step,
  releases,
}: {
  step: ReleaseStep;
  releases: readonly ReleaseContents[];
}) {
  const rows = releases.flatMap((contents) =>
    stepBlockers(step, contents).map((blocker) => ({ contents, blocker })),
  );
  if (rows.length === 0) return null;
  return (
    <section
      aria-label={step === 'close' ? 'Stops closing' : 'Stops the production mark'}
      className="flex flex-col gap-1.5 rounded-lg border border-line bg-wash-2 px-3 py-2"
      data-testid={`${TEST_ID}.Blockers`}
    >
      <Heading>{step === 'close' ? 'Stops closing' : 'Stops the production mark'}</Heading>
      <ul className="m-0 flex list-none flex-col gap-1 p-0 text-[12.5px] text-ink">
        {rows.map(({ contents, blocker }) => (
          <li key={`${contents.releaseId}:${blocker.kind}`} className="flex flex-wrap gap-x-2">
            {releases.length > 1 && <span className="text-ink-3">{nameOf(contents)}:</span>}
            <BlockerText blocker={blocker} />
          </li>
        ))}
      </ul>
    </section>
  );
}

function BlockerText({ blocker }: { blocker: StepBlocker }) {
  return (
    <>
      <span>{stepBlockerLabels[blocker.kind]}</span>
      {blocker.kind === 'must-test'
        && blocker.keys.map((key) => <IssueKey key={key} issueKey={key} />)}
    </>
  );
}

function IssueKey({ issueKey }: { issueKey: string }) {
  return (
    <RouterLink
      to={`/issues/${encodeURIComponent(issueKey)}`}
      data-testid={`${TEST_ID}.IssueLink`}
      className="font-mono text-[12px] text-steel no-underline hover:underline"
    >
      {issueKey}
    </RouterLink>
  );
}

/** One release's issues that have not passed, by state, with what closing does to each. */
function Unpassed({
  step,
  contents,
  stacks,
  named,
}: {
  step: ReleaseStep;
  contents: ReleaseContents;
  stacks: readonly Stack[] | undefined;
  named: boolean;
}) {
  const unpassed = unpassedIssues(contents);
  const next = stacks?.find((stack) => stack.id === contents.stackId)?.openRelease?.version;
  const moveTo = next ? `${contents.stackName} ${next}` : 'the next release';

  return (
    <div className="flex flex-col gap-1.5">
      {named && <h4 className="m-0 text-[12px] font-semibold text-ink-2">{nameOf(contents)}</h4>}
      {unpassed.length === 0 && (
        <p className="m-0 text-[12.5px] text-ink-3">Every issue has passed.</p>
      )}
      {UNPASSED.map((state) => {
        const issues = unpassed.filter((issue) => issue.testState === state);
        if (issues.length === 0) return null;
        return (
          <div key={state}>
            <p className="m-0 text-[11.5px] text-ink-3">{testStateLabels[state]}</p>
            <ul className="m-0 list-none p-0">
              {issues.map((issue) => (
                <li
                  key={issue.key}
                  className="flex flex-wrap items-baseline gap-x-2 border-t border-line py-1 text-[12.5px] first:border-t-0"
                >
                  <IssueKey issueKey={issue.key} />
                  <span className="min-w-0 flex-1 text-ink">{issue.title}</span>
                  {step === 'close' && (
                    <span className="text-ink-2">
                      {movesAtClose(issue) ? `moves to ${moveTo}` : 'stays, unverified'}
                    </span>
                  )}
                </li>
              ))}
            </ul>
          </div>
        );
      })}
    </div>
  );
}

function Needs({ unmet }: { unmet: readonly StepNeed[] }) {
  return (
    <section
      aria-label="Needs"
      className="flex flex-col gap-1"
      data-testid={`${TEST_ID}.NeedsList`}
    >
      <Heading>Needs left behind</Heading>
      <ul className="m-0 list-none p-0">
        {unmet.map(({ pair, need }) => (
          <li
            key={pairId(pair)}
            className="flex flex-wrap items-baseline gap-x-2 border-t border-line py-1 text-[12.5px] first:border-t-0"
          >
            <span className="min-w-0 flex-1 text-ink">
              <IssueKey issueKey={pair.key} /> needs <IssueKey issueKey={pair.needsKey} />{' '}
              <span className="text-ink-3">{need.title}</span>
            </span>
            <span className="text-ink-2">{needWhere(need)}</span>
            {need.failed && (
              <span className="text-[color:var(--color-failed)]">failed testing</span>
            )}
          </li>
        ))}
      </ul>
    </section>
  );
}

/** A finding stays open and workable after the close, so it is counted and linked, never blocked on. */
function OpenFindings({
  projectId,
  releases,
}: {
  projectId: string;
  releases: readonly ReleaseContents[];
}) {
  const open = releases.filter((contents) => contents.openFindingCount > 0);
  if (open.length === 0) return null;

  return (
    <div className="flex flex-col gap-1" data-testid={`${TEST_ID}.OpenFindings`}>
      {open.map((contents) => (
        <p key={contents.releaseId} className="m-0 flex flex-wrap gap-x-2 text-[12.5px] text-ink">
          {releases.length > 1 && <span className="text-ink-3">{nameOf(contents)}:</span>}
          <span>{`${plural(contents.openFindingCount, 'finding')} still to verify`}</span>
          <RouterLink
            to={findingsPath(projectId, contents.releaseId)}
            data-testid={`${TEST_ID}.FindingsLink`}
            className="text-steel no-underline hover:underline"
          >
            Show findings
          </RouterLink>
        </p>
      ))}
    </div>
  );
}

/**
 * The releases that could take the step too. Each is read before it is offered: only one that is ready
 * for the step is, and the two then go together or not at all.
 */
function OfferedReleases({
  step,
  offered,
  disabled,
  onAdd,
}: {
  step: ReleaseStep;
  offered: readonly OtherRelease[];
  disabled: boolean;
  onAdd: (releaseId: string) => void;
}) {
  const reads = useStepContents(offered.map((release) => release.releaseId));

  return (
    <div className="flex flex-col items-start gap-1.5">
      {offered.map(({ releaseId, name }, index) => {
        const query = reads[index];
        return (
          <DataRegion
            key={releaseId}
            testId={`${TEST_ID}.Offered`}
            state={{ ...query, refetch: () => void query.refetch() }}
          >
            {(contents) =>
              stepBlockers(step, contents).length > 0 ? (
                <p className="m-0 text-[12.5px] text-ink-3">
                  {step === 'close'
                    ? `${name} is not ready to close.`
                    : `${name} cannot be marked in production.`}
                </p>
              ) : (
                <Button
                  size="sm"
                  disabled={disabled}
                  onClick={() => onAdd(releaseId)}
                  data-testid={`${TEST_ID}.AlsoButton`}
                >
                  {step === 'close' ? `Close ${name} too` : `Mark ${name} in production too`}
                </Button>
              )
            }
          </DataRegion>
        );
      })}
    </div>
  );
}
