/** Plan 043, S1 — what closing moved to the next release, with the verdict each left with (AC17). */
import { CircleX } from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';
import type { CarriedIssue } from '../../api/types';
import { formatDateTime } from '../../lib/format';
import { checkedSurfaceLabels, verdictResultLabels } from '../../lib/labels';

const TEST_ID = 'ReleaseContents';

export function CarriedList({
  projectId,
  carried,
}: {
  projectId: string;
  carried: readonly CarriedIssue[];
}) {
  if (carried.length === 0) return null;
  return (
    <section
      aria-labelledby="carried-title"
      className="overflow-hidden rounded-xl border border-line bg-panel"
      data-testid={`${TEST_ID}.CarriedList`}
    >
      <h2
        id="carried-title"
        className="m-0 border-b border-line bg-field/60 px-3.5 py-2 text-[13px] font-semibold text-ink"
      >
        {`Carried to the next release · ${carried.length}`}
      </h2>
      <ul className="m-0 list-none p-0">
        {carried.map(({ key, title, releaseId, version, verdict }) => (
          <li
            key={key}
            className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-line px-3.5 py-2 text-[12px] text-ink-3 first:border-t-0"
          >
            <RouterLink
              to={`/issues/${encodeURIComponent(key)}`}
              data-testid={`${TEST_ID}.CarriedIssueLink`}
              className="font-mono text-steel no-underline hover:underline"
            >
              {key}
            </RouterLink>
            <span className="min-w-0 flex-1 text-[13px] text-ink">{title}</span>
            <span className="inline-flex items-center gap-1 text-[color:var(--color-failed)]">
              <CircleX aria-hidden className="size-3" />
              {verdictResultLabels[verdict.result]}
            </span>
            {verdict.checked && <span>{checkedSurfaceLabels[verdict.checked]}</span>}
            <span>{`by ${verdict.recordedBy.displayName}, ${formatDateTime(verdict.recordedAt)}`}</span>
            <RouterLink
              to={`/projects/${projectId}/releases/${releaseId}`}
              data-testid={`${TEST_ID}.CarriedReleaseLink`}
              className="text-steel no-underline hover:underline"
            >
              {`now in ${version}`}
            </RouterLink>
          </li>
        ))}
      </ul>
    </section>
  );
}
