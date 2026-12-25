/**
 * Plan 051, S4: the drawer's Tests tab. Each linked case with its result for the open release, the
 * one button that runs what still needs running, and linking and suggesting as the story page offers
 * them. Results are recorded in the runner only.
 */
import { CircleAlert, CircleCheck, CircleDashed, CircleX, History, Link2, Sparkles } from 'lucide-react';
import { useRef, useState } from 'react';
import { Link as RouterLink, useLocation } from 'react-router-dom';
import {
  useAssist,
  useCaseSuggestions,
  useIssueProposals,
  useIssueTestCases,
  useReleaseProof,
} from '../../api/queries';
import type { IssueTestCase, ProofCase, ProofIssue, ReleaseProof, Stack } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { DataRegion, type DataRegionState } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { formatDateTime, plural } from '../../lib/format';
import { proofStateLabels, releaseCaseOutcomeLabels } from '../../lib/labels';
import { casesToRun, useStartTesting } from '../runs/useStartTesting';
import { CasesToReview } from '../tracker/CasesToReview';
import { LinkCasesDialog } from '../tracker/LinkedCasesPanel';
import { SuggestKeyNotices, SuggestionRunLine } from '../tracker/SuggestCasesNotices';
import { useSuggestCases } from '../tracker/useSuggestCases';

interface Story {
  proof: ReleaseProof;
  /** Undefined for a story the open release does not count. */
  issue: ProofIssue | undefined;
}

export function StoryTests({
  projectId,
  issueKey,
  releaseId,
  stacks,
}: {
  projectId: string;
  issueKey: string;
  /** The open release of the story's stack; undefined for a story with none. */
  releaseId: string | undefined;
  /** The stacks read, which is what says whether there is a release at all. */
  stacks: DataRegionState<Stack[]>;
}) {
  const proof = useReleaseProof(releaseId);
  const linked = useIssueTestCases(issueKey);

  const state: DataRegionState<Story | null> = releaseId
    ? {
        data: proof.data && {
          proof: proof.data,
          issue: proof.data.issues.find((row) => row.key === issueKey),
        },
        isPending: proof.isPending,
        isError: proof.isError,
        error: proof.error,
        isFetching: proof.isFetching,
        dataUpdatedAt: proof.dataUpdatedAt,
        refetch: () => void proof.refetch(),
      }
    : { ...stacks, data: stacks.data === undefined ? undefined : null };

  return (
    <>
      <DataRegion testId="StoryDrawer.Tests" state={state}>
        {(story) =>
          story?.issue ? (
            <ReleaseTests projectId={projectId} proof={story.proof} issue={story.issue} />
          ) : (
            <OutsideTheRelease projectId={projectId} linked={linked.data ?? []} />
          )
        }
      </DataRegion>
      <CaseLinks
        projectId={projectId}
        issueKey={issueKey}
        linked={linked.data}
        failed={linked.isError ? linked.error : null}
        onRetry={() => void linked.refetch()}
      />
    </>
  );
}

function ReleaseTests({
  projectId,
  proof,
  issue,
}: {
  projectId: string;
  proof: ReleaseProof;
  issue: ProofIssue;
}) {
  const testing = useStartTesting();
  const location = useLocation();
  const gate = useCan(projectId);
  const mayRun = !gate.pending && gate.can('result:submit');
  const reason = mayRun ? undefined : gate.reason('result:submit');

  const toRun = casesToRun(issue).length;
  const from = `${location.pathname}${location.search}`;
  const run = (caseIds?: string[]) => testing.start({ proof, issue, from, caseIds });
  const refused = testing.refused?.issueKey === issue.key ? testing.refused : null;

  return (
    <div className="flex flex-col gap-3">
      <div data-testid="StoryDrawer.Proof" className="flex flex-col gap-0.5">
        <p className="m-0 text-[13px] font-semibold text-ink">{proofStateLabels[issue.proof]}</p>
        <p className="m-0 text-[12.5px] text-ink-2">{summaryOf(proof, issue)}</p>
      </div>

      {toRun > 0 && (
        <div className="flex flex-wrap items-center gap-2">
          <Button
            variant="primary"
            size="sm"
            disabled={!mayRun || testing.starting}
            title={reason}
            onClick={() => run()}
            data-testid={issue.openRun ? 'StoryDrawer.ContinueButton' : 'StoryDrawer.RunButton'}
          >
            {issue.openRun ? 'Continue' : `Run the ${toRun} to test`}
          </Button>
          {!gate.pending && reason && (
            <span data-testid="StoryDrawer.RunReason" className="text-[12px] text-ink-2">
              {reason}
            </span>
          )}
        </div>
      )}

      {refused && (
        <div role="alert">
          <Banner tone="warn" data-testid="StoryDrawer.RunRefused" className="items-center">
            <span className="min-w-0 flex-1">{refused.text}</span>
            {refused.runAnyway && (
              <Button
                size="sm"
                disabled={testing.starting}
                onClick={refused.runAnyway}
                data-testid="StoryDrawer.RunAnyway"
              >
                Run anyway
              </Button>
            )}
          </Banner>
        </div>
      )}

      {issue.cases.length === 0 ? (
        <p data-testid="StoryDrawer.Tests.Empty" className="m-0 text-[12.5px] text-ink-2">
          No test case yet. Link the cases that prove this story, or ask for suggestions.
        </p>
      ) : (
        <ul className="m-0 flex list-none flex-col divide-y divide-line p-0">
          {issue.cases.map((linked) => (
            <CaseRow
              key={linked.caseId}
              projectId={projectId}
              linked={linked}
              disabled={!mayRun || testing.starting}
              reason={reason}
              onRun={() => run([linked.caseId])}
            />
          ))}
        </ul>
      )}
    </div>
  );
}

function summaryOf(proof: ReleaseProof, issue: ProofIssue): string {
  const release = `${proof.stackName} ${proof.version}`;
  if (issue.cases.length === 0) return `Nothing proves this story on ${release}.`;

  const passed = issue.cases.filter((linked) => linked.outcome === 'PASSED').length;
  const sentence = `${passed} of ${plural(issue.cases.length, 'case')} passed on ${release}.`;
  return issue.releaseState === 'IN' ? sentence : `${sentence} The story is not in the release yet.`;
}

const OUTCOME_LOOK = {
  PASSED: { Icon: CircleCheck, ink: 'text-[color:var(--color-passed)]' },
  FAILED: { Icon: CircleX, ink: 'text-[color:var(--color-failed)]' },
  BLOCKED_OR_SKIPPED: { Icon: CircleAlert, ink: 'text-[color:var(--color-blocked)]' },
  NOT_RUN: { Icon: CircleDashed, ink: 'text-ink-3' },
  STALE: { Icon: History, ink: 'text-ink-3' },
} as const;

function CaseRow({
  projectId,
  linked,
  disabled,
  reason,
  onRun,
}: {
  projectId: string;
  linked: ProofCase;
  disabled: boolean;
  reason: string | undefined;
  onRun: () => void;
}) {
  const { Icon, ink } = OUTCOME_LOOK[linked.outcome];
  const runLabel = linked.outcome === 'NOT_RUN' ? 'Run' : 'Run again';
  const facts = [
    releaseCaseOutcomeLabels[linked.outcome],
    linked.executedBy && `by ${linked.executedBy.displayName}`,
    linked.executedAt && formatDateTime(linked.executedAt),
    linked.build && `build ${linked.build}`,
  ].filter(Boolean);

  return (
    <li data-testid="StoryDrawer.Case" className="flex items-start gap-2 py-2.5">
      <Icon aria-hidden className={`mt-0.5 size-4 flex-none ${ink}`} />
      <div className="min-w-0 flex-1">
        <p className="m-0 text-[13px] text-ink">
          <Identifier variant="muted">{linked.caseKey}</Identifier>{' '}
          <RouterLink
            to={`/projects/${projectId}/cases/${linked.caseId}`}
            data-testid="StoryDrawer.Case.Title"
            className="text-ink no-underline hover:text-steel hover:underline"
          >
            {linked.title}
          </RouterLink>
        </p>
        <p className="m-0 text-[12px] text-ink-2">{facts.join(' · ')}</p>
      </div>
      <Button
        size="sm"
        disabled={disabled}
        title={reason}
        aria-label={`${runLabel}: ${linked.caseKey}`}
        onClick={onRun}
        data-testid="StoryDrawer.RerunButton"
      >
        {runLabel}
      </Button>
    </li>
  );
}

/** An issue no open release counts (a sub-task, or work in no release) still names its linked cases. */
function OutsideTheRelease({
  projectId,
  linked,
}: {
  projectId: string;
  linked: readonly IssueTestCase[];
}) {
  return (
    <div className="flex flex-col gap-2">
      <p data-testid="StoryDrawer.Proof" className="m-0 text-[12.5px] text-ink-2">
        No open release counts this issue, so there is no result to show for it.
      </p>
      {linked.length > 0 && (
        <ul className="m-0 flex list-none flex-col divide-y divide-line p-0">
          {linked.map((row) => (
            <li key={row.caseId} data-testid="StoryDrawer.Case" className="py-2 text-[13px]">
              <Identifier variant="muted">{row.caseKey}</Identifier>{' '}
              <RouterLink
                to={`/projects/${projectId}/cases/${row.caseId}`}
                data-testid="StoryDrawer.Case.Title"
                className="text-ink no-underline hover:text-steel hover:underline"
              >
                {row.title}
              </RouterLink>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function CaseLinks({
  projectId,
  issueKey,
  linked,
  failed,
  onRetry,
}: {
  projectId: string;
  issueKey: string;
  /** Undefined until read. A save replaces the whole set, so nothing links before it is. */
  linked: IssueTestCase[] | undefined;
  failed: unknown;
  onRetry: () => void;
}) {
  const [linking, setLinking] = useState(false);
  const assist = useAssist();
  const ai = assist.data?.enabled === true;
  const suggesting = useSuggestCases(projectId, { enabled: ai });
  const run = suggesting.runOf(issueKey);
  const suggestions = useCaseSuggestions(issueKey);
  const proposals = useIssueProposals(projectId, issueKey);
  const reviewing = (suggestions.data?.length ?? 0) + (proposals.data?.items.length ?? 0) > 0;
  const body = useRef<HTMLDivElement>(null);

  return (
    <div className="mt-4 flex flex-col gap-3 border-t border-line pt-3">
      <div className="flex flex-wrap gap-2">
        <PermissionGate projectId={projectId} permission="issue:write">
          {({ allowed, reason }) => (
            <Button
              size="sm"
              disabled={!allowed || !linked}
              title={allowed ? undefined : reason}
              onClick={() => setLinking(true)}
              data-testid="StoryDrawer.LinkCases"
            >
              <Link2 aria-hidden className="size-3" />
              Link test cases
            </Button>
          )}
        </PermissionGate>
        {ai && (
          <PermissionGate projectId={projectId} permission="project:contribute">
            {({ allowed, reason }) => (
              <Button
                size="sm"
                disabled={!allowed || run?.state === 'looking'}
                title={allowed ? undefined : reason}
                onClick={() => suggesting.suggest([issueKey])}
                data-testid="StoryDrawer.SuggestCases"
              >
                <Sparkles aria-hidden className="size-3" />
                Suggest cases
              </Button>
            )}
          </PermissionGate>
        )}
      </div>

      {failed !== null && (
        <Banner tone="bad" data-testid="StoryDrawer.LinkFailed" className="items-center">
          <span className="min-w-0 flex-1">
            The linked cases could not be read, so they cannot be changed. {describeError(failed).body}
          </span>
          <Button size="sm" onClick={onRetry} data-testid="StoryDrawer.LinkFailed.Retry">
            Try again
          </Button>
        </Banner>
      )}

      <div ref={body} tabIndex={-1} className="focus:outline-none">
        <SuggestKeyNotices
          needsKey={suggesting.needsKey}
          onClose={suggesting.closeKeyPrompt}
          problem={suggesting.problem}
        />
        <SuggestionRunLine
          projectId={projectId}
          run={run}
          reviewing={reviewing}
          onReread={suggesting.reread}
        />
        <CasesToReview
          projectId={projectId}
          issueKey={issueKey}
          onDecided={() => body.current?.focus()}
        />
      </div>

      {linking && linked && (
        <LinkCasesDialog
          projectId={projectId}
          issueKey={issueKey}
          linked={linked}
          onClose={() => setLinking(false)}
        />
      )}
    </div>
  );
}
