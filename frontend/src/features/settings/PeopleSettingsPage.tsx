import { useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import { useProject, useProjectPeople, useRoles, useTeams, useUsers } from '../../api/queries';
import { useCan } from '../../auth/useCan';
import { DataRegion, GridSkeleton, type DataRegionState } from '../../components/DataRegion';
import { PageHeader } from '../../components/PageHeader';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import {
  hasNoManager,
  managerRoleOf,
  memberRoleOf,
  projectPeople,
} from '../admin/roleAccess';
import { AddPeopleDialog } from './AddPeopleDialog';
import { InvitePersonDialog } from './InvitePersonDialog';
import { PeopleTable, type PeopleList } from './PeopleTable';
import { SettingsSubnav } from './SettingsSubnav';

/**
 * Who is on one project, and who manages it (034 S1).
 *
 * Readable by anybody on the project. The controls are **absent** without `project:members`, not
 * disabled: the spec offers a Member a list, and a column of greyed buttons would be most of it.
 */
export function PeopleSettingsPage() {
  const { projectId = '' } = useParams();
  const [dialog, setDialog] = useState<'add' | 'invite' | null>(null);
  const project = useProject(projectId);
  const gate = useCan(projectId);
  const canManage = gate.can('project:members');
  const region = usePeopleList(projectId);

  return (
    <div>
      <PageHeader
        views={<SettingsSubnav projectId={projectId} />}
        testId="People.Header"
        title="People"
        documentTitle={project.data ? `People · ${project.data.name}` : 'People'}
        subtitle="Who is on this project, and who manages it."
        actions={
          canManage && (
            <>
              <Button onClick={() => setDialog('invite')} data-testid="People.InviteButton">
                Invite by email
              </Button>
              <Button variant="primary" onClick={() => setDialog('add')} data-testid="People.AddButton">
                Add people
              </Button>
            </>
          )
        }
      />

      {dialog === 'add' && <AddPeopleDialog projectId={projectId} onClose={() => setDialog(null)} />}
      {dialog === 'invite' && (
        <InvitePersonDialog projectId={projectId} onClose={() => setDialog(null)} />
      )}

      <DataRegion testId="People.List" state={region} skeleton={<GridSkeleton rows={5} />}>
        {(list) => (
          <>
            {/* Only to a reader of the project: the list a stranger gets holds none of its grants,
                which is not the same fact as the project having no Manager. */}
            {list.noManager && gate.can('project:read') && (
              <div className="mb-3" data-testid="People.NoManagerBanner">
                <Banner tone="warn">
                  <span>This project has no Manager. A Company Admin can make someone Manager.</span>
                </Banner>
              </div>
            )}
            <PeopleTable
              list={list}
              canManage={canManage}
              projectName={project.data?.name ?? 'this project'}
            />
          </>
        )}
      </DataRegion>
    </div>
  );
}

/**
 * The four reads behind the list, as one region: without the teams a replaced row would read as
 * live, and without the people an invited person would read as joined.
 */
function usePeopleList(projectId: string): DataRegionState<PeopleList> {
  const grants = useProjectPeople(projectId);
  const teams = useTeams();
  const users = useUsers();
  const roles = useRoles();
  const reads = [grants, teams, users, roles];

  const data = useMemo<PeopleList | undefined>(() => {
    if (!grants.data || !teams.data || !users.data || !roles.data) return undefined;
    return {
      rows: projectPeople(grants.data, teams.data, projectId),
      noManager: hasNoManager(grants.data, projectId),
      invited: new Set(users.data.filter((user) => user.status === 'INVITED').map((user) => user.id)),
      teams: new Map(teams.data.map((team) => [team.id, team])),
      managerRole: managerRoleOf(roles.data),
      memberRole: memberRoleOf(roles.data),
    };
  }, [grants.data, teams.data, users.data, roles.data, projectId]);

  const failed = reads.find((read) => read.isError);
  return {
    data,
    isPending: reads.some((read) => read.isPending),
    isError: !!failed,
    error: failed?.error,
    isFetching: reads.some((read) => read.isFetching),
    dataUpdatedAt: grants.dataUpdatedAt,
    refetch: () => reads.forEach((read) => void read.refetch()),
  };
}
