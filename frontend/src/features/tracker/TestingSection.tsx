/**
 * Plan 043, S4 — what testing found on this issue, release by release, newest first: the latest verdict
 * with its note and evidence, the earlier ones behind **History**. And the must-test mark.
 */
import { useState } from 'react';
import { useUpdateIssue } from '../../api/queries';
import type { Issue, TestVerdict } from '../../api/types';
import { useCan } from '../../auth/useCan';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { formatDateTime } from '../../lib/format';
import { checkedSurfaceLabels, verdictResultLabels } from '../../lib/labels';

const TEST_ID = 'IssueDetail';

export function TestingSection({ issue }: { issue: Issue }) {
  if (issue.verdicts.length === 0) return null;
  return (
    <Panel title="Testing" testId={`${TEST_ID}.TestingSection`}>
      <div className="flex flex-col gap-4">
        {byRelease(issue.verdicts).map((verdicts) => (
          <ReleaseVerdicts key={verdicts[0].releaseId} verdicts={verdicts} />
        ))}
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

function ReleaseVerdicts({ verdicts }: { verdicts: TestVerdict[] }) {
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
      <Verdict verdict={latest} />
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
                  <Verdict verdict={verdict} />
                </li>
              ))}
            </ol>
          )}
        </>
      )}
    </section>
  );
}

function Verdict({ verdict }: { verdict: TestVerdict }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
        <strong className="text-ink">{verdictResultLabels[verdict.result]}</strong>
        {verdict.checked && <span>{checkedSurfaceLabels[verdict.checked]}</span>}
        <span>{`by ${verdict.recordedBy.displayName}`}</span>
        <span>{formatDateTime(verdict.recordedAt)}</span>
      </p>
      {verdict.note && <MarkdownText text={verdict.note} attachments={verdict.attachments} />}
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
