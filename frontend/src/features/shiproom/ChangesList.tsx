import {
  Ban,
  CircleCheck,
  CircleDot,
  CircleX,
  Hammer,
  Minus,
  Plus,
  type LucideIcon,
} from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';

import { useReleaseChanges } from '../../api/queries';
import type { ReleaseChange, ReleaseChangeKind } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { formatCount, formatDate, formatDateTime } from '../../lib/format';
import { homeActorName, releaseChangeKindLabels } from '../../lib/labels';
import { storyPath } from './shipPaths';

const TEST_ID = 'ShipRoom.Changes';

const MARKS: Record<ReleaseChangeKind, { icon: LucideIcon; color: string }> = {
  ISSUE_ADDED: { icon: Plus, color: 'var(--color-text-faint)' },
  ISSUE_BUILT: { icon: Hammer, color: 'var(--color-skipped)' },
  ISSUE_REMOVED: { icon: Minus, color: 'var(--color-text-faint)' },
  ISSUE_BLOCKED: { icon: Ban, color: 'var(--color-blocked)' },
  ISSUE_UNBLOCKED: { icon: CircleDot, color: 'var(--color-steel)' },
  CASE_FAILED: { icon: CircleX, color: 'var(--color-failed)' },
  CASE_PASSED: { icon: CircleCheck, color: 'var(--color-passed)' },
};

/** Plan 051, S6, region 4: what changed in the release since the previous working day, newest first. */
export function ChangesList({
  projectId,
  stackId,
  releaseId,
}: {
  projectId: string;
  stackId: string;
  releaseId: string;
}) {
  const changes = useReleaseChanges(releaseId);

  return (
    <section aria-labelledby="ship-changes">
      <h2 id="ship-changes" className="m-0 mb-2.5 text-[14px] font-semibold text-ink">
        Since yesterday
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Region`}
        state={{ ...changes, refetch: () => void changes.refetch() }}
        isEmpty={(data) => data.items.length === 0}
        empty={{
          kind: 'no-records',
          title: 'Nothing changed',
          body: 'Nothing has changed in this release since the previous working day.',
        }}
      >
        {(data) => (
          <>
            <p className="m-0 mb-1 text-[12px] text-ink-3">{`Since ${formatDate(data.from)}`}</p>
            <ul data-testid={TEST_ID} className="m-0 list-none p-0">
              {data.items.map((change) => (
                <ChangeRow
                  key={`${change.kind} ${change.at} ${change.issueKey ?? ''} ${change.caseKey ?? ''}`}
                  change={change}
                  projectId={projectId}
                  stackId={stackId}
                />
              ))}
            </ul>
            {data.total > data.items.length && (
              <p className="mt-2 mb-0 text-[12px] text-ink-3">
                {`The newest ${formatCount(data.items.length)} of ${formatCount(data.total)} changes.`}
              </p>
            )}
          </>
        )}
      </DataRegion>
    </section>
  );
}

function ChangeRow({
  change,
  projectId,
  stackId,
}: {
  change: ReleaseChange;
  projectId: string;
  stackId: string;
}) {
  const { icon: Icon, color } = MARKS[change.kind];

  return (
    <li
      data-testid={`${TEST_ID}.Row`}
      className="flex items-start gap-2 border-t border-line py-2 text-[13px] first:border-t-0"
    >
      <Icon aria-hidden className="mt-0.5 size-4 shrink-0" style={{ color }} />
      <div className="min-w-0">
        <p className="m-0 text-ink">
          <span className="font-medium">{releaseChangeKindLabels[change.kind]}</span>{' '}
          {change.issueKey && (
            <RouterLink
              to={storyPath(projectId, stackId, change.issueKey)}
              className="text-steel no-underline hover:underline"
            >
              <Identifier>{change.issueKey}</Identifier>
            </RouterLink>
          )}{' '}
          {change.caseKey && <Identifier>{change.caseKey}</Identifier>} {change.title}
        </p>
        <p className="m-0 text-[12px] text-ink-3">
          {`${homeActorName(change.by)} · ${formatDateTime(change.at)}`}
        </p>
      </div>
    </li>
  );
}
