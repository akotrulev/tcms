/**
 * Plan 046 — how a finding reads wherever it is named: its kind, its state and whether it is complete, each
 * as words with an icon, and the list of them under a release row, on a run and on an issue.
 */
import { Bug, CircleCheck, CircleDot, CircleHelp, CircleSlash, TriangleAlert } from 'lucide-react';
import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { FindingKind, FindingMark, FindingStatus } from '../../api/types';
import { findingPath } from '../../lib/findingPaths';
import { findingKindLabels, findingStatusLabels } from '../../lib/labels';

const MARK = 'inline-flex items-center gap-1 whitespace-nowrap';

export function FindingKindMark({ kind }: { kind: FindingKind }) {
  const Icon = kind === 'QUESTION' ? CircleHelp : Bug;
  return (
    <span className={MARK}>
      <Icon aria-hidden className="size-3 text-ink-3" />
      {findingKindLabels[kind]}
    </span>
  );
}

const STATUS_ICONS = { OPEN: CircleDot, LOGGED: CircleCheck, CLOSED: CircleSlash } as const;

export function FindingStatusMark({ status }: { status: FindingStatus }) {
  const Icon = STATUS_ICONS[status];
  return (
    <span className={MARK}>
      <Icon aria-hidden className="size-3 text-ink-3" />
      {findingStatusLabels[status]}
    </span>
  );
}

export function IncompleteMark() {
  return (
    <span className={MARK}>
      <TriangleAlert aria-hidden className="size-3 text-[color:var(--color-retest)]" />
      Not complete
    </span>
  );
}

export function IssueFindings<Mark extends FindingMark>({
  projectId,
  findings,
  testId = 'ReleaseContents.IssueFindings',
  detail,
}: {
  projectId: string;
  findings: readonly Mark[];
  testId?: string;
  /** What else a row says, where the page around it does not: the release, the issue it was found in. */
  detail?: (finding: Mark) => ReactNode;
}) {
  if (findings.length === 0) return null;

  return (
    <ul
      aria-label="Findings"
      className="m-0 mt-1 flex list-none flex-col gap-0.5 p-0 text-[12px] text-ink-2"
      data-testid={testId}
    >
      {findings.map((finding) => (
        <li key={finding.id} className="flex flex-wrap items-center gap-x-2">
          <RouterLink
            to={findingPath(projectId, finding.releaseId, finding.id)}
            data-testid={`${testId}.Link`}
            className="text-steel no-underline hover:underline"
          >
            <span className="font-mono">{`#${finding.number}`}</span> {finding.title}
          </RouterLink>
          {finding.kind === 'QUESTION' && <FindingKindMark kind={finding.kind} />}
          {finding.status === 'LOGGED' && finding.issueKey ? (
            <span className={MARK}>
              <CircleCheck aria-hidden className="size-3 text-ink-3" />
              {'Logged as '}
              <RouterLink
                to={`/issues/${encodeURIComponent(finding.issueKey)}`}
                data-testid={`${testId}.IssueLink`}
                className="font-mono text-steel no-underline hover:underline"
              >
                {finding.issueKey}
              </RouterLink>
            </span>
          ) : (
            <FindingStatusMark status={finding.status} />
          )}
          {detail && <span className="text-ink-3">{detail(finding)}</span>}
        </li>
      ))}
    </ul>
  );
}
