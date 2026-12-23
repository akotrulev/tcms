import type { UseQueryResult } from '@tanstack/react-query';
import type { AiShare, Baseline, ChangeCounts, ProjectAiShare, ShareWeek } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { formatCount, formatDate, formatPercent } from '../../lib/format';
import { HomeRegion } from './HomeRegion';

const HEADING = 'm-0 mb-1 text-[12px] font-semibold text-ink-3';
const ROW = 'flex flex-wrap items-center gap-x-3 gap-y-0.5 py-1 text-[12.5px] text-ink';

export function AiShareRegion({
  query,
  noProject,
}: {
  query: UseQueryResult<AiShare>;
  noProject: boolean;
}) {
  return (
    <HomeRegion
      testId="Home.AiShare"
      title="AI share"
      query={query}
      noProject={noProject}
      isEmpty={({ projects }) => projects.length === 0}
      emptyTitle="No project to measure"
    >
      {({ last30Days, weeks, projects }) => (
        <div className="flex flex-col gap-3 py-3">
          <Figure counts={last30Days} />
          <Weeks weeks={weeks} />
          <Projects projects={projects} />
        </div>
      )}
    </HomeRegion>
  );
}

function Figure({ counts }: { counts: ChangeCounts }) {
  if (counts.percent === null) {
    return <p className="m-0 text-[13px] text-ink-2">No changes in the last 30 days.</p>;
  }

  return (
    <div>
      <p className="m-0 flex flex-wrap items-baseline gap-x-2 text-[12.5px] text-ink-2">
        <span className="text-[24px] font-semibold text-ink">{formatShare(counts.percent)}</span>{' '}
        <span>of issue changes in the last 30 days were made by AI</span>
      </p>
      <p className="m-0 text-[12.5px] text-ink-3">{threeCounts(counts)}</p>
    </div>
  );
}

/** The bar only draws what the text beside it says. */
function Weeks({ weeks }: { weeks: ShareWeek[] }) {
  return (
    <div>
      <h3 className={HEADING}>Week by week, from each Monday</h3>
      <ol className="m-0 list-none p-0">
        {weeks.map(({ weekStart, counts }) => (
          <li key={weekStart} className={ROW} data-testid="Home.AiShare.Week">
            <span className="text-[11.5px] text-ink-4">{formatDate(weekStart)}</span>{' '}
            <span aria-hidden="true" className="h-1.5 w-24 overflow-hidden rounded-full bg-wash-3 sm:w-40">
              <span className="block h-full bg-steel" style={{ width: `${counts.percent ?? 0}%` }} />
            </span>{' '}
            <span className="font-medium">{formatShare(counts.percent)}</span>{' '}
            {counts.percent !== null && <span className="text-ink-3">{threeCounts(counts)}</span>}
          </li>
        ))}
      </ol>
    </div>
  );
}

function Projects({ projects }: { projects: ProjectAiShare[] }) {
  return (
    <div>
      <h3 className={HEADING}>By project, last 30 days</h3>
      <ul className="m-0 list-none p-0">
        {projects.map(({ projectId, projectKey, last30Days, baseline }) => (
          <li key={projectId} className={ROW} data-testid="Home.AiShare.Project">
            <Identifier>{projectKey}</Identifier>{' '}
            <span className="font-medium">{formatShare(last30Days.percent)}</span>{' '}
            {last30Days.percent !== null && <span className="text-ink-3">{threeCounts(last30Days)}</span>}{' '}
            <span className="ml-auto text-ink-3">{baselineText(baseline)}</span>
          </li>
        ))}
      </ul>
    </div>
  );
}

/** No change is not a share of zero. */
function formatShare(percent: number | null): string {
  return percent === null ? 'No changes' : formatPercent(percent, 0);
}

function threeCounts({ ai, people, automatic }: ChangeCounts): string {
  return `AI ${formatCount(ai)} · People ${formatCount(people)} · Automatic ${formatCount(automatic)}`;
}

function baselineText({ day, counts }: Baseline): string {
  if (day !== null) return `measuring, day ${day} of 30`;
  const percent = counts?.percent ?? null;
  return percent === null ? 'Baseline: no changes' : `Baseline ${formatPercent(percent, 0)}`;
}
