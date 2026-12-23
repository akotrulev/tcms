import type { ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import type { HomeActivity, HomeIssue, HomeRelease, HomeRun, Project } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { Badge } from '../../components/kit';
import { formatAge, formatCount } from '../../lib/format';
import { homeIssueRoleLabels } from '../../lib/labels';
import { HomeRegion } from './HomeRegion';
import { issuePath, releasePath, runPath } from './homeLinks';

const ROW = 'flex flex-wrap items-baseline gap-x-3 gap-y-0.5 py-1.5 text-[12.5px] text-ink';
const LINK = 'text-inherit no-underline hover:text-steel hover:underline';

export function InProgressRegion({
  query,
  projects,
  noProject,
}: {
  query: UseQueryResult<HomeActivity>;
  /** A run names its project by key; its page needs the id. */
  projects: Project[];
  noProject: boolean;
}) {
  return (
    <HomeRegion
      testId="Home.InProgress"
      title="In progress"
      query={query}
      noProject={noProject}
      isEmpty={({ issues, releases, runs, aiQueued, aiRunning }) =>
        issues.length + releases.length + runs.length + aiQueued + aiRunning === 0
      }
      emptyTitle="Nothing is in progress"
    >
      {({ issues, issuesTotal, releases, runs, aiQueued, aiRunning }) => (
        <div className="flex flex-col gap-3 py-3">
          {issues.length > 0 && (
            <Section title="Issues">
              {issues.map((issue) => (
                <Issue key={issue.issueKey} issue={issue} />
              ))}
            </Section>
          )}
          {issuesTotal > issues.length && (
            <p className="m-0 text-[12px] text-ink-3" data-testid="Home.InProgress.Capped">
              {`Showing ${formatCount(issues.length)} of ${formatCount(issuesTotal)} issues. Pick a project to narrow the list.`}
            </p>
          )}
          {releases.length > 0 && (
            <Section title="Releases being tested">
              {releases.map((release) => (
                <Release key={release.releaseId} release={release} />
              ))}
            </Section>
          )}
          {runs.length > 0 && (
            <Section title="Runbook runs">
              {runs.map((run) => (
                <Run
                  key={run.runId}
                  run={run}
                  projectId={projects.find((project) => project.key === run.projectKey)?.id}
                />
              ))}
            </Section>
          )}
          {aiQueued + aiRunning > 0 && (
            <p className="m-0 text-[12.5px] text-ink-2" data-testid="Home.InProgress.Ai">
              {`AI work: ${formatCount(aiQueued)} queued, ${formatCount(aiRunning)} running`}
            </p>
          )}
        </div>
      )}
    </HomeRegion>
  );
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div>
      <h3 className="m-0 mb-1 text-[12px] font-semibold text-ink-3">{title}</h3>
      <ul className="m-0 list-none p-0">{children}</ul>
    </div>
  );
}

function Issue({ issue }: { issue: HomeIssue }) {
  return (
    <li className={ROW} data-testid="Home.InProgress.Issue">
      <Identifier variant="muted">{issue.projectKey}</Identifier>{' '}
      <span className="min-w-0 flex-1">
        <RouterLink
          to={issuePath(issue.issueKey)}
          className={LINK}
          data-testid="Home.InProgress.Issue.Link"
        >
          <Identifier>{issue.issueKey}</Identifier> {issue.summary ?? issue.title}
        </RouterLink>
      </span>{' '}
      {issue.blocked && <Badge tone="blocked">Blocked</Badge>}{' '}
      <span className="text-ink-3">{homeIssueRoleLabels[issue.role]}</span>{' '}
      <span className="text-ink-3">{issue.assignee?.displayName ?? 'Unassigned'}</span>
    </li>
  );
}

function Release({ release }: { release: HomeRelease }) {
  return (
    <li className={ROW} data-testid="Home.InProgress.Release">
      <Identifier variant="muted">{release.projectKey}</Identifier>{' '}
      <span className="min-w-0 flex-1">
        <RouterLink
          to={releasePath(release.projectId, release.releaseId)}
          className={LINK}
          data-testid="Home.InProgress.Release.Link"
        >
          {release.stackName} <Identifier>{release.version}</Identifier>
        </RouterLink>
      </span>{' '}
      <span className="text-ink-2">
        {`${formatCount(release.passed)} passed, ${formatCount(release.failed)} failed, ${formatCount(release.toTest)} to test`}
      </span>{' '}
      <span className="text-ink-3">{release.inProduction ? 'In production' : 'Not in production'}</span>
    </li>
  );
}

function Run({ run, projectId }: { run: HomeRun; projectId: string | undefined }) {
  const name = `${run.areaName ?? 'No area'}, part ${run.part}`;

  return (
    <li className={ROW} data-testid="Home.InProgress.Run">
      <Identifier variant="muted">{run.projectKey}</Identifier>{' '}
      <span className="min-w-0 flex-1">
        {projectId === undefined ? (
          name
        ) : (
          <RouterLink
            to={runPath(projectId, run.releaseId, run.runId)}
            className={LINK}
            data-testid="Home.InProgress.Run.Link"
          >
            {name}
          </RouterLink>
        )}
      </span>{' '}
      <span className="text-ink-3">{`Started by ${run.startedBy.displayName}, ${formatAge(run.startedAt)}`}</span>
    </li>
  );
}
