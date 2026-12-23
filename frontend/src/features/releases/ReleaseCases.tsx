/**
 * Plan 047, S3 and S4 — an issue's linked cases in the verdict drawer, and Suggest and Run for an
 * area or part on the release page. A closed release lists the cases and offers nothing.
 */
import {
  Circle,
  CircleCheck,
  CircleSlash,
  CircleX,
  History,
  Link2,
  Play,
  Sparkles,
  type LucideIcon,
} from 'lucide-react';
import { useRef, useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useAssist, useIssueTestCases, useReleaseIssueCases } from '../../api/queries';
import type {
  IssueTestCase,
  ReleaseCase,
  ReleaseContents,
  ReleaseIssue,
  ReleaseIssueCases,
} from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { PermissionGate } from '../../components/PermissionGate';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { releaseCaseOutcomeLabels, statusLabels } from '../../lib/labels';
import { CasesToReview } from '../tracker/CasesToReview';
import { LinkCasesDialog } from '../tracker/LinkedCasesPanel';
import { SuggestKeyNotices, SuggestionRunLine } from '../tracker/SuggestCasesNotices';
import { useSuggestCases } from '../tracker/useSuggestCases';
import { useRunCases, type RunRefused } from './useRunCases';

const TEST_ID = 'Verdict';

/** The two verdicts results can point to. */
export type SuggestedResult = NonNullable<ReleaseIssueCases['suggestedResult']>;

const LOOK: Record<ReleaseCase['outcome'], { Icon: LucideIcon; colour: string }> = {
  PASSED: { Icon: CircleCheck, colour: 'var(--color-passed)' },
  FAILED: { Icon: CircleX, colour: 'var(--color-failed)' },
  BLOCKED_OR_SKIPPED: { Icon: CircleSlash, colour: 'var(--color-blocked)' },
  NOT_RUN: { Icon: Circle, colour: 'var(--color-untested)' },
  STALE: { Icon: History, colour: 'var(--color-skipped)' },
};

export function ReleaseCases({
  projectId,
  releaseId,
  issue,
  release,
  onUseResults,
}: {
  projectId: string;
  releaseId: string;
  issue: ReleaseIssue;
  release: Pick<ReleaseContents, 'version' | 'stackName' | 'status'>;
  /** `note` is one line per case. Fills the form; it saves nothing. */
  onUseResults: (result: SuggestedResult, note: string) => void;
}) {
  const read = useReleaseIssueCases(releaseId, issue.key);
  const heading = useRef<HTMLHeadingElement>(null);
  const open = release.status === 'CUT';

  return (
    <section
      aria-labelledby={`${TEST_ID}.CasesHeading`}
      className="flex flex-col gap-2 border-b border-line pb-3"
      data-testid={`${TEST_ID}.Cases`}
    >
      <h3
        ref={heading}
        id={`${TEST_ID}.CasesHeading`}
        tabIndex={-1}
        className="m-0 text-[12.5px] font-semibold text-ink"
      >
        Test cases
      </h3>
      <DataRegion
        testId={`${TEST_ID}.CasesRegion`}
        state={{ ...read, refetch: () => void read.refetch() }}
      >
        {(loaded) => (
          <>
            <CaseList projectId={projectId} cases={loaded.cases} />
            {open && (
              <ResultActions
                projectId={projectId}
                issueKey={issue.key}
                release={release}
                read={loaded}
                onUseResults={onUseResults}
              />
            )}
          </>
        )}
      </DataRegion>
      {open && (
        <LinkingAndReview
          projectId={projectId}
          issue={issue}
          onDecided={() => heading.current?.focus()}
        />
      )}
    </section>
  );
}

function CaseList({ projectId, cases }: { projectId: string; cases: readonly ReleaseCase[] }) {
  if (cases.length === 0) {
    return (
      <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.NoCases`}>
        No test case is linked to this issue.
      </p>
    );
  }
  return (
    <ul className="m-0 flex list-none flex-col gap-1.5 p-0" data-testid={`${TEST_ID}.CaseList`}>
      {cases.map((row) => (
        <CaseRow key={row.caseId} row={row} projectId={projectId} />
      ))}
    </ul>
  );
}

function CaseRow({ row, projectId }: { row: ReleaseCase; projectId: string }) {
  const { Icon, colour } = LOOK[row.outcome];

  return (
    <li data-testid={`${TEST_ID}.CaseRow`}>
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-[13px]">
        <Identifier variant="muted">{row.caseKey}</Identifier>
        <RouterLink
          to={`/projects/${projectId}/cases/${row.caseId}`}
          data-testid={`${TEST_ID}.CaseRow.Title`}
          className="min-w-0 text-ink no-underline hover:text-steel hover:underline"
        >
          {row.title}
        </RouterLink>
      </p>
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
        <span className="inline-flex items-center gap-1 text-ink-2">
          <Icon aria-hidden className="size-3" style={{ color: colour }} />
          {resultWords(row)}
        </span>
        {row.runId && row.runKey && (
          <RouterLink
            to={`/projects/${projectId}/runs/${row.runId}`}
            data-testid={`${TEST_ID}.CaseRow.Run`}
            className="font-mono text-steel no-underline hover:underline"
          >
            {row.runKey}
          </RouterLink>
        )}
        {row.executedBy && <span>{`by ${row.executedBy.displayName}`}</span>}
        {row.executedAt && <span>{formatDateTime(row.executedAt)}</span>}
      </p>
    </li>
  );
}

function resultWords({ outcome, statusKind }: ReleaseCase): string {
  if (outcome === 'STALE' && statusKind) return `${statusLabels[statusKind]}, before the last change`;
  if (outcome === 'BLOCKED_OR_SKIPPED' && statusKind) return statusLabels[statusKind];
  return releaseCaseOutcomeLabels[outcome];
}

const noteOf = (cases: readonly ReleaseCase[]) =>
  cases
    .map((row) => {
      const run = row.runKey ? ` (${row.runKey})` : '';
      return `- ${row.caseKey} ${row.title}: ${resultWords(row)}${run}`;
    })
    .join('\n');

/** What the read offers: filling the verdict, and starting or continuing a run. */
function ResultActions({
  projectId,
  issueKey,
  release,
  read,
  onUseResults,
}: {
  projectId: string;
  issueKey: string;
  release: Pick<ReleaseContents, 'version' | 'stackName'>;
  read: ReleaseIssueCases;
  onUseResults: (result: SuggestedResult, note: string) => void;
}) {
  const running = useRunCases(projectId, release);
  const { suggestedResult, openRun, cases } = read;
  if (!suggestedResult && !openRun && cases.length === 0) return null;

  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        {suggestedResult && (
          <Button
            size="sm"
            onClick={() => onUseResults(suggestedResult, noteOf(cases))}
            data-testid={`${TEST_ID}.UseResultsButton`}
          >
            Use these results
          </Button>
        )}
        {openRun ? (
          <Button size="sm" asChild>
            <RouterLink
              to={`/projects/${projectId}/runs/${openRun.runId}`}
              data-testid={`${TEST_ID}.ContinueRunLink`}
            >
              <Play aria-hidden className="size-3" />
              {`Continue ${openRun.runKey}`}
            </RouterLink>
          </Button>
        ) : (
          cases.length > 0 && (
            <PermissionGate projectId={projectId} permission="result:submit">
              {({ allowed, reason }) => (
                <Button
                  size="sm"
                  disabled={!allowed || running.starting}
                  title={allowed ? undefined : reason}
                  onClick={() => running.run(issueKey, cases.map((row) => row.caseId))}
                  data-testid={`${TEST_ID}.RunCasesButton`}
                >
                  <Play aria-hidden className="size-3" />
                  {running.starting ? 'Starting…' : 'Run cases'}
                </Button>
              )}
            </PermissionGate>
          )
        )}
      </div>
      <RunRefusal
        projectId={projectId}
        refused={running.refused}
        testId={`${TEST_ID}.RunAnywayButton`}
      />
    </>
  );
}

/** Suggesting, linking by hand and deciding what waits, as on the issue's page. */
function LinkingAndReview({
  projectId,
  issue,
  onDecided,
}: {
  projectId: string;
  issue: ReleaseIssue;
  onDecided: () => void;
}) {
  const ai = useAssist().data?.enabled === true;
  const suggesting = useSuggestCases(projectId, { enabled: ai });
  const run = suggesting.runOf(issue.key);
  /* The issue's own links, not its tasks', read on each press: the dialog's save replaces them. */
  const own = useIssueTestCases(issue.key, { enabled: false });
  const [linking, setLinking] = useState<IssueTestCase[]>();
  const reviewing = issue.cases.toReview > 0;

  const link = async () => {
    const read = await own.refetch();
    if (read.isSuccess) setLinking(read.data);
  };

  return (
    <>
      <div className="flex flex-wrap items-center gap-2">
        {ai && (
          <PermissionGate projectId={projectId} permission="project:contribute">
            {({ allowed, reason }) => (
              <Button
                size="sm"
                disabled={!allowed || run?.state === 'looking'}
                title={allowed ? undefined : reason}
                onClick={() => suggesting.suggest([issue.key])}
                data-testid={`${TEST_ID}.SuggestCasesButton`}
              >
                <Sparkles aria-hidden className="size-3" />
                Suggest cases
              </Button>
            )}
          </PermissionGate>
        )}
        <PermissionGate projectId={projectId} permission="issue:write">
          {({ allowed, reason }) => (
            <Button
              size="sm"
              disabled={!allowed}
              title={allowed ? undefined : reason}
              aria-busy={own.isFetching}
              onClick={() => void link()}
              data-testid={`${TEST_ID}.LinkCasesButton`}
            >
              <Link2 aria-hidden className="size-3" />
              Link test cases
            </Button>
          )}
        </PermissionGate>
      </div>
      {own.isError && (
        <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
          The linked cases could not be read. Press Link test cases to try again.
        </p>
      )}
      {linking && (
        <LinkCasesDialog
          projectId={projectId}
          issueKey={issue.key}
          linked={linking}
          onClose={() => setLinking(undefined)}
        />
      )}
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
      {reviewing && (
        <CasesToReview projectId={projectId} issueKey={issue.key} onDecided={onDecided} />
      )}
    </>
  );
}

/**
 * Suggest and Run for one area or part, over the whole of it: an area listed under two audiences, or
 * narrowed by a filter, is still one tester's unit.
 */
export function AreaCaseActions({
  projectId,
  release,
  label,
  audienceName,
  issues,
  suggest,
}: {
  projectId: string;
  release: Pick<ReleaseContents, 'version' | 'stackName'>;
  /** The area, with its part when it is split. */
  label: string;
  audienceName: string;
  /** Every issue of the part. */
  issues: readonly ReleaseIssue[];
  /** Absent with AI off. */
  suggest?: {
    looking: (issueKey: string) => boolean;
    onSuggest: (issueKeys: readonly string[]) => void;
  };
}) {
  const running = useRunCases(projectId, release);
  const caseIds = [...new Set(issues.flatMap((issue) => issue.cases.caseIds))];
  const bare = issues
    .filter((issue) => issue.cases.linked === 0 && issue.cases.toReview === 0)
    .map((issue) => issue.key);
  const asking = suggest ? bare.filter((key) => !suggest.looking(key)) : [];
  if (caseIds.length === 0 && (!suggest || bare.length === 0)) return null;

  return (
    <div className="flex flex-col items-start gap-1.5 px-3.5 pb-1.5">
      <div className="flex flex-wrap items-center gap-2">
        {suggest && bare.length > 0 && (
          <Button
            size="sm"
            aria-label={`Suggest cases for ${label}, ${audienceName}`}
            disabled={asking.length === 0}
            onClick={() => suggest.onSuggest(asking)}
            data-testid="ReleaseContents.SuggestCasesButton"
          >
            <Sparkles aria-hidden className="size-3" />
            Suggest cases
          </Button>
        )}
        {caseIds.length > 0 && (
          <PermissionGate projectId={projectId} permission="result:submit">
            {({ allowed, reason }) => (
              <Button
                size="sm"
                aria-label={`Run cases for ${label}, ${audienceName}`}
                disabled={!allowed || running.starting}
                title={allowed ? undefined : reason}
                onClick={() => running.run(label, caseIds)}
                data-testid="ReleaseContents.RunCasesButton"
              >
                <Play aria-hidden className="size-3" />
                {running.starting ? 'Starting…' : 'Run cases'}
              </Button>
            )}
          </PermissionGate>
        )}
      </div>
      <RunRefusal
        projectId={projectId}
        refused={running.refused}
        testId="ReleaseContents.RunAnywayButton"
      />
    </div>
  );
}

function RunRefusal({
  projectId,
  refused,
  testId,
}: {
  projectId: string;
  refused: RunRefused | null;
  testId: string;
}) {
  if (!refused) return null;

  return (
    <div className="flex flex-col items-start gap-1.5">
      <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
        {refused.text}
      </p>
      {refused.runAnyway && (
        <PermissionGate projectId={projectId} permission="project:contribute">
          {({ allowed, reason }) => (
            <Button
              size="sm"
              disabled={!allowed}
              title={allowed ? undefined : reason}
              onClick={refused.runAnyway}
              data-testid={testId}
            >
              Run anyway
            </Button>
          )}
        </PermissionGate>
      )}
    </div>
  );
}
