import { ArrowRight } from 'lucide-react';
import { Link as RouterLink, useParams, useSearchParams } from 'react-router-dom';
import { useProjects, useToday } from '../../api/queries';
import type { Project } from '../../api/types';
import { EmptyState } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { NextUpCard } from './NextUpCard';
import { SprintPulse } from './SprintPulse';
import { TodayList } from './TodayList';

/**
 * Today (plan 051): the one thing to do next, then everything else that waits. One component for a
 * project's Today, which adds the sprint pulse, and, without a `:projectId`, for everyone's, which
 * takes `?project=`.
 */
export function TodayPage() {
  const { projectId } = useParams();
  const [params, setParams] = useSearchParams();
  const shownId = projectId ?? params.get('project') ?? undefined;

  const today = useToday(shownId);
  const projects = useProjects();
  const open = (projects.data ?? []).filter((project) => !project.archived);
  const noProject = !projectId && projects.data !== undefined && open.length === 0;
  const showProject = !projectId;

  const chooseProject = (value: string) =>
    setParams(
      (current) => {
        const next = new URLSearchParams(current);
        if (value === '') next.delete('project');
        else next.set('project', value);
        return next;
      },
      { replace: true },
    );

  return (
    <div>
      <PageHeader
        testId="Today.Header"
        title="Today"
        subtitle="What to do next, and what else waits."
        actions={
          <div className="flex flex-wrap items-center gap-3">
            {!projectId && (
              <ProjectFilter projects={open} value={shownId ?? ''} onChange={chooseProject} />
            )}
            <Button asChild>
              <RouterLink
                to={shownId ? `/activity?project=${encodeURIComponent(shownId)}` : '/activity'}
                className="no-underline"
                data-testid="Today.ActivityLink"
              >
                What happened <ArrowRight aria-hidden className="size-3.5" />
              </RouterLink>
            </Button>
          </div>
        }
      />

      {noProject ? (
        <NoProject />
      ) : (
        <div className="mx-auto flex max-w-[1200px] flex-wrap items-start gap-x-8 gap-y-7">
          <div className="flex min-w-0 flex-[999_1_34rem] flex-col gap-7">
            <NextUpCard query={today} showProject={showProject} />
            <TodayList owner="YOU" query={today} showProject={showProject} />
            <TodayList owner="ANYONE" query={today} showProject={showProject} />
          </div>
          {projectId && <SprintPulse projectId={projectId} />}
        </div>
      )}
    </div>
  );
}

function NoProject() {
  return (
    <EmptyState
      testId="Today.NoProject"
      kind="by-design"
      title="No project yet"
      body="You are on no project, so there is nothing to show here."
      action={
        <Button asChild size="sm">
          <RouterLink to="/projects" data-testid="Today.NoProject.Projects">
            Go to Projects
          </RouterLink>
        </Button>
      }
    />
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
        data-testid="Today.ProjectFilter"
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
