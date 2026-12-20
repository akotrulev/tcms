import { useState } from 'react';
import { ApiError } from '../../api/client';
import { useGrantRole, useProjectPeople, useRoles, useTeams, useUsers } from '../../api/queries';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import {
  Button,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { describeError } from '../../lib/describeError';
import { memberRoleOf, namesProject } from '../admin/roleAccess';
import { useReturnFocus } from './useReturnFocus';

const TestId = 'AddPeople';

/**
 * Adds a person or a team of the company to a project, as Member (034 S2).
 *
 * The picker is the company's people and teams, less those the project has granted already.
 * Somebody who reaches the project only through a company-wide grant **is** offered: a grant of
 * their own is the only way to make them Manager here.
 */
export function AddPeopleDialog({ projectId, onClose }: { projectId: string; onClose: () => void }) {
  const users = useUsers();
  const teams = useTeams();
  const grants = useProjectPeople(projectId);
  const roles = useRoles();
  const grant = useGrantRole();
  const [subject, setSubject] = useState('');
  const returnFocus = useReturnFocus();

  const reads = [users, teams, grants, roles];
  const loading = reads.some((read) => read.isPending);
  const failed = reads.find((read) => read.isError);

  const onProject = (grants.data ?? []).filter((held) => namesProject(held, projectId));
  const takenUsers = new Set(onProject.map((held) => held.user?.id));
  const takenTeams = new Set(onProject.map((held) => held.team?.id));
  const people = (users.data ?? []).filter(
    (user) => user.status !== 'DEACTIVATED' && !takenUsers.has(user.id),
  );
  const groups = (teams.data ?? []).filter((team) => !takenTeams.has(team.id));
  const nobodyLeft = !loading && !failed && people.length === 0 && groups.length === 0;
  const memberRole = memberRoleOf(roles.data ?? []);

  const fieldError =
    grant.error instanceof ApiError && grant.error.fieldErrors
      ? Object.values(grant.error.fieldErrors).flat().join(' ')
      : undefined;
  const formError = grant.error && !fieldError ? describeError(grant.error).body : undefined;

  const submit = (event: React.FormEvent) => {
    event.preventDefault();
    const [kind, id] = subject.split(':');
    if (!memberRole || !id) return;
    grant.mutate(
      {
        roleId: memberRole.id,
        projectId,
        userId: kind === 'user' ? id : null,
        teamId: kind === 'team' ? id : null,
      },
      { onSuccess: onClose },
    );
  };

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" onCloseAutoFocus={returnFocus} data-testid={TestId}>
        <form onSubmit={submit} noValidate aria-busy={grant.isPending}>
          <DialogHeader>
            <DialogTitle>Add people</DialogTitle>
          </DialogHeader>

          <div className="mt-4 flex flex-col gap-4">
            {formError && (
              <div data-testid={`${TestId}.Error`}>
                <Banner tone="bad">
                  <span role="alert">{formError}</span>
                </Banner>
              </div>
            )}
            {failed && (
              <div data-testid={`${TestId}.LoadError`}>
                <Banner tone="bad">
                  <span role="alert">{describeError(failed.error).body}</span>{' '}
                  <Button
                    size="sm"
                    onClick={() => reads.forEach((read) => void read.refetch())}
                    data-testid={`${TestId}.Retry`}
                  >
                    Try again
                  </Button>
                </Banner>
              </div>
            )}

            <Field
              label="Person or team"
              htmlFor="add-people-subject"
              error={fieldError}
              help="They join as Member. Make them Manager from the list afterwards."
            >
              <NativeSelect
                id="add-people-subject"
                value={subject}
                disabled={loading || !!failed || nobodyLeft}
                onChange={(event) => setSubject(event.target.value)}
                data-testid={`${TestId}.Picker`}
              >
                <option value="">
                  {loading
                    ? 'Loading people…'
                    : nobodyLeft
                      ? 'Everybody is on this project already'
                      : 'Choose a person or a team'}
                </option>
                {people.map((user) => (
                  <option key={user.id} value={`user:${user.id}`}>
                    {user.displayName} — {user.email}
                  </option>
                ))}
                {groups.map((team) => (
                  <option key={team.id} value={`team:${team.id}`}>
                    {team.name} (team)
                  </option>
                ))}
              </NativeSelect>
            </Field>
          </div>

          <DialogFooter>
            <Button variant="quiet" onClick={onClose} data-testid={`${TestId}.Cancel`}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              disabled={!subject || !memberRole || grant.isPending}
              data-testid={`${TestId}.Submit`}
            >
              {grant.isPending ? 'Adding…' : 'Add'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
