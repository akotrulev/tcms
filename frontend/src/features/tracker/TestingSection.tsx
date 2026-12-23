/**
 * Plan 043, S4 — what testing found on this issue, release by release, newest first: the latest verdict
 * with its note and evidence, the earlier ones behind **History**. The findings found in it (plan 046).
 * And the must-test mark.
 */
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import { useUpdateIssue } from '../../api/queries';
import type { Issue, RunEvidence, TestVerdict } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { checkedSurfaceLabels, verdictResultLabels } from '../../lib/labels';
import { findingPath } from '../../lib/findingPaths';
import { runPath } from '../../lib/runbookPaths';
import { IssueFindings } from '../releases/IssueFindings';
import { RunResultView } from '../releases/RunResultView';
import { verdictAuthor } from '../releases/testingSummary';

const TEST_ID = 'IssueDetail';

export function TestingSection({ issue }: { issue: Issue }) {
  if (issue.verdicts.length === 0 && issue.findings.length === 0) return null;
  return (
    <Panel title="Testing" testId={`${TEST_ID}.TestingSection`}>
      <div className="flex flex-col gap-4">
        {byRelease(issue.verdicts).map((verdicts) => (
          <ReleaseVerdicts
            key={verdicts[0].releaseId}
            projectId={issue.projectId}
            verdicts={verdicts}
          />
        ))}
        {issue.findings.length > 0 && (
          <section aria-label="Findings found in this issue" className="flex flex-col gap-1">
            <h3 className="m-0 text-[12.5px] font-semibold text-ink">Found in this issue</h3>
            <IssueFindings
              projectId={issue.projectId}
              findings={issue.findings}
              testId={`${TEST_ID}.Findings`}
              detail={(finding) => `${finding.stackName} ${finding.version}`}
            />
          </section>
        )}
      </div>
    </Panel>
  );
}

/** The verdicts come newest first, so each release's first is its latest and the groups are in order. */
function byRelease(verdicts: readonly TestVerdict[]): TestVerdict[][] {
  const releases = new Map<string, TestVerdict[]>();
  for (const verdict of verdicts) {
    const of = releases.get(verdict.releaseId) ?? [];
    of.push(verdict);
    releases.set(verdict.releaseId, of);
  }
  return [...releases.values()];
}

function ReleaseVerdicts({
  projectId,
  verdicts,
}: {
  projectId: string;
  verdicts: TestVerdict[];
}) {
  const [open, setOpen] = useState(false);
  const [latest, ...earlier] = verdicts;

  return (
    <section
      aria-label={`${latest.stackName} ${latest.version}`}
      className="flex flex-col gap-2"
    >
      <h3 className="m-0 text-[12.5px] font-semibold text-ink">
        {`${latest.stackName} ${latest.version}`}
      </h3>
      <Verdict projectId={projectId} verdict={latest} />
      {earlier.length > 0 && (
        <>
          <Button
            size="sm"
            variant="quiet"
            className="self-start"
            aria-expanded={open}
            onClick={() => setOpen((current) => !current)}
            data-testid={`${TEST_ID}.TestingHistoryButton`}
          >
            {`History · ${earlier.length}`}
          </Button>
          {open && (
            <ol className="m-0 flex list-none flex-col gap-3 border-l border-line p-0 pl-3">
              {earlier.map((verdict) => (
                <li key={verdict.id}>
                  <Verdict projectId={projectId} verdict={verdict} />
                </li>
              ))}
            </ol>
          )}
        </>
      )}
    </section>
  );
}

function Verdict({ projectId, verdict }: { projectId: string; verdict: TestVerdict }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
        <strong className="text-ink">{verdictResultLabels[verdict.result]}</strong>
        {verdict.checked && <span>{checkedSurfaceLabels[verdict.checked]}</span>}
        <span>{`by ${verdictAuthor(verdict)}`}</span>
        <span>{formatDateTime(verdict.recordedAt)}</span>
      </p>
      {verdict.note && <MarkdownText text={verdict.note} attachments={verdict.attachments} />}
      {verdict.findingId && (
        <RouterLink
          to={findingPath(projectId, verdict.releaseId, verdict.findingId)}
          className="self-start text-[12.5px] text-steel underline"
          data-testid={`${TEST_ID}.VerdictFindingLink`}
        >
          {`Finding ${verdict.findingNumber}`}
        </RouterLink>
      )}
      {verdict.runEvidence && (
        <Evidence
          projectId={projectId}
          releaseId={verdict.releaseId}
          evidence={verdict.runEvidence}
        />
      )}
    </div>
  );
}

/** What the run a verdict names saw of this issue (plan 045). */
function Evidence({
  projectId,
  releaseId,
  evidence,
}: {
  projectId: string;
  releaseId: string;
  evidence: RunEvidence;
}) {
  return (
    <div className="flex flex-col gap-1 border-l border-line pl-3 text-[12.5px] text-ink-2">
      <RouterLink
        to={runPath(projectId, releaseId, evidence.runId)}
        className="self-start text-steel underline"
        data-testid={`${TEST_ID}.RunLink`}
      >
        {`Run ${evidence.number}`}
      </RouterLink>
      <ul
        aria-label={`Results of run ${evidence.number}`}
        className="m-0 flex list-none flex-col gap-2 p-0"
      >
        {evidence.results.map((result) => (
          <RunResultView key={result.testId} result={result} testId={`${TEST_ID}.Run`} />
        ))}
      </ul>
    </div>
  );
}

/** A release cannot close while a must-test issue has not passed. Shown as asked while it saves. */
export function MustTestSwitch({ issue }: { issue: Issue }) {
  const update = useUpdateIssue(issue.key);
  const gate = useCan(issue.projectId);
  const checked = update.isPending ? update.variables.mustTest === true : issue.mustTest;

  return (
    <label className="flex min-h-6 cursor-pointer items-center gap-2 text-[12.5px] text-ink has-disabled:cursor-not-allowed">
      <input
        type="checkbox"
        role="switch"
        className="size-4 accent-steel"
        checked={checked}
        disabled={!gate.can('issue:write') || update.isPending}
        onChange={(event) => update.mutate({ mustTest: event.target.checked })}
        data-testid={`${TEST_ID}.MustTestSwitch`}
      />
      Must test
    </label>
  );
}
