import { useSearchParams } from 'react-router-dom';
import { useAiShare, useHomeActivity, useNeedsYou, useProjects } from '../../api/queries';
import type { HomePeriod, Project } from '../../api/types';
import { PageHeader } from '../../components/PageHeader';
import { Segmented } from '../../components/kit';
import { NativeSelect } from '../../components/ui/native-select';
import { homePeriodLabels } from '../../lib/labels';
import { AiShareRegion } from './AiShareRegion';
import { DigestRegion } from './DigestRegion';
import { DoneRegion } from './DoneRegion';
import { InProgressRegion } from './InProgressRegion';
import { NeedsYouRegion } from './NeedsYouRegion';

const DEFAULT_PERIOD: HomePeriod = '7d';

const PERIODS: { value: HomePeriod; testId: string }[] = [
  { value: '1d', testId: 'Home.SinceFilter.Today' },
  { value: '7d', testId: 'Home.SinceFilter.Week' },
  { value: '30d', testId: 'Home.SinceFilter.Month' },
];

/**
 * Home (plan 049): what waits on the reader, what happened, what is in progress and what was done,
 * and the share AI did, over every project they can open. Both filters live in the address, and each
 * region fails alone.
 */
export function HomePage() {
  const [params, setParams] = useSearchParams();
  const projectId = params.get('project') ?? undefined;
  const since = PERIODS.find(({ value }) => value === params.get('since'))?.value ?? DEFAULT_PERIOD;

  const projects = useProjects();
  const open = (projects.data ?? []).filter((project) => !project.archived);
  const noProject = projects.data !== undefined && open.length === 0;

  const needsYou = useNeedsYou(projectId);
  const activity = useHomeActivity(projectId, since);
  const aiShare = useAiShare(projectId);

  const setFilter = (name: 'project' | 'since', value: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (value === '') next.delete(name);
        else next.set(name, value);
        return next;
      },
      { replace: true },
    );

  return (
    <div>
      <PageHeader
        testId="Home.Header"
        title="Home"
        subtitle="What waits on you, what is in progress and what was done."
        actions={
          <div className="flex flex-wrap items-center gap-3">
            <ProjectFilter
              projects={open}
              value={projectId ?? ''}
              onChange={(value) => setFilter('project', value)}
            />
            <Segmented
              label="Done in"
              testId="Home.SinceFilter"
              value={since}
              options={PERIODS.map((period) => ({ ...period, label: homePeriodLabels[period.value] }))}
              onChange={(value) => setFilter('since', value === DEFAULT_PERIOD ? '' : value)}
            />
          </div>
        }
      />

      <div className="flex flex-col gap-3.5">
        <NeedsYouRegion query={needsYou} noProject={noProject} />
        <DigestRegion
          query={activity}
          projects={open}
          projectId={projectId}
          since={since}
          noProject={noProject}
        />
        <InProgressRegion query={activity} projects={projects.data ?? []} noProject={noProject} />
        <DoneRegion query={activity} noProject={noProject} />
        <AiShareRegion query={aiShare} noProject={noProject} />
      </div>
    </div>
  );
}

function ProjectFilter({
  projects,
  value,
  onChange,
}: {
  projects: Project[];
  value: string;
  onChange: (projectId: string) => void;
}) {
  const listed = value === '' || projects.some((project) => project.id === value);

  return (
    <label className="flex items-center gap-2 text-[12px] text-ink-3">
      Project
      <NativeSelect
        className="w-auto"
        value={value}
        onChange={(event) => onChange(event.target.value)}
        data-testid="Home.ProjectFilter"
      >
        <option value="">All projects</option>
        {/* An address can name a project the list does not; the control must not claim "All". */}
        {!listed && <option value={value}>Another project</option>}
        {projects.map((project) => (
          <option key={project.id} value={project.id}>
            {`${project.key} — ${project.name}`}
          </option>
        ))}
      </NativeSelect>
    </label>
  );
}
