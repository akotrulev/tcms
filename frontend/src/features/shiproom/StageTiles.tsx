import { Link as RouterLink } from 'react-router-dom';

import { useReleaseProof } from '../../api/queries';
import type { ProofIssue, ReleaseProof } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Skeleton } from '../../components/ui';
import { formatCount } from '../../lib/format';
import { boardPath } from './shipPaths';

const TEST_ID = 'ShipRoom.Stages';

type StageKey = 'TO_DO' | 'WORKING' | 'IN_REVIEW' | 'IN_RELEASE';

const STAGES: { key: StageKey; label: string; note: (rows: ProofIssue[]) => string | null }[] = [
  {
    key: 'TO_DO',
    label: 'To do',
    note: (rows) => counted(rows, (row) => row.proof === 'NO_CASES', 'with no test case'),
  },
  { key: 'WORKING', label: 'Working', note: (rows) => counted(rows, (row) => row.blocked, 'blocked') },
  {
    key: 'IN_REVIEW',
    label: 'In review',
    note: (rows) => counted(rows, (row) => row.proof === 'TO_TEST', 'still to test'),
  },
  {
    key: 'IN_RELEASE',
    label: 'In release',
    note: (rows) => counted(rows, (row) => row.proof === 'PROVEN', 'proven'),
  },
];

function counted(rows: ProofIssue[], test: (row: ProofIssue) => boolean, words: string) {
  const count = rows.filter(test).length;
  return count === 0 ? null : `${formatCount(count)} ${words}`;
}

/**
 * A story in the release is In release whatever its status. A status with no role is To do: the
 * seeded ones without one are New and Refining.
 */
function stageOf(issue: ProofIssue): StageKey {
  if (issue.releaseState === 'IN') return 'IN_RELEASE';
  if (issue.statusRole === 'WORKING') return 'WORKING';
  if (issue.statusRole === 'IN_REVIEW' || issue.statusRole === 'DONE') return 'IN_REVIEW';
  return 'TO_DO';
}

/** Plan 051, S6, region 3: where the release's stories are. */
export function StageTiles({ releaseId }: { releaseId: string }) {
  const proof = useReleaseProof(releaseId);

  return (
    <section aria-labelledby="ship-stages">
      <h2 id="ship-stages" className="m-0 mb-2.5 text-[14px] font-semibold text-ink">
        Where the work is
      </h2>
      <DataRegion
        testId={`${TEST_ID}.Region`}
        state={{ ...proof, refetch: () => void proof.refetch() }}
        skeleton={<Skeleton className="h-28 rounded-xl" />}
        isEmpty={(data) => data.issues.length === 0}
        empty={{
          kind: 'no-records',
          title: 'No story in this release yet',
          body: 'A story shows here once it targets the release.',
        }}
      >
        {(data) => <Tiles proof={data} />}
      </DataRegion>
    </section>
  );
}

function Tiles({ proof }: { proof: ReleaseProof }) {
  return (
    <div data-testid={TEST_ID} className="flex flex-wrap gap-3">
      {STAGES.map((stage) => {
        const rows = proof.issues.filter((issue) => stageOf(issue) === stage.key);
        const note = stage.note(rows);
        return (
          <RouterLink
            key={stage.key}
            to={boardPath(proof.projectId, proof.stackId)}
            data-testid={`${TEST_ID}.${stage.key}`}
            className="flex min-w-0 flex-[1_1_150px] flex-col gap-2 rounded-xl border border-line bg-panel p-3.5 text-ink no-underline hover:border-line-strong"
          >
            <span className="text-[13px] font-medium text-ink-2">{stage.label}</span>
            <b className="font-mono text-[24px] leading-none font-semibold tabular-nums">
              {formatCount(rows.length)}
            </b>
            <span className="flex flex-wrap gap-x-2 text-[12px] text-ink-3">
              {rows.map((row) => (
                <Identifier key={row.key}>{row.key}</Identifier>
              ))}
            </span>
            {note && <span className="text-[12px] text-ink-2">{note}</span>}
          </RouterLink>
        );
      })}
    </div>
  );
}
