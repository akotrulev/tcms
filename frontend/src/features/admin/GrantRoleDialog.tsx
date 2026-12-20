import { useMemo, useState } from 'react';
import { ApiError } from '../../api/client';
import { useGrantRole, useRoles, useTeams, useUsers } from '../../api/queries';
import type { RoleAssignment } from '../../api/types';
import { PermissionGate } from '../../components/PermissionGate';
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
import { roleLabels } from '../../lib/labels';
import { isManagerRole } from './roleAccess';

/**
 * Granting a role across the company — `company:members`' affordance on Teams & roles.
 *
 * Two kinds of grant are made here, and both name no project: a company role (Company Admin,
 * Account Manager, Finance), and **Member on every project**. A role on one project is granted on
 * that project's People screen (034), and `Manager` is for a person on one project, so it is offered
 * nowhere here. ~~A scope select that offered any project role on any project~~ → gone with 034.
 *
 * ## The submit button is the gated affordance, not the button that opens this dialog
 *
 * The opener is ungated and Grant is disabled with a reason: the *action* is Grant, and opening a
 * form refuses nothing.
 *
 * Every field is a choice from a list the server just supplied, so the only client-side rule is
 * "pick something"; the interesting refusals are facts only the server holds, and land on the
 * control that caused them.
 */

const TestId = 'Admin.Grant';

export function GrantRoleDialog({
  open,
  onClose,
  onGranted,
}: {
  open: boolean;
  onClose: () => void;
  onGranted: (assignment: RoleAssignment) => void;
}) {
  const roles = useRoles();
  const users = useUsers();
  const teams = useTeams();
  const grant = useGrantRole();

  const [roleId, setRoleId] = useState('');
  const [subject, setSubject] = useState('');
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | undefined>();

  /*
    `assignable` drops the two credential ceilings. SYSTEM grants live in an instance-level table
    only the operator writes. A Manager is told by what it holds rather than by its name.
  */
  const grantableRoles = useMemo(
    () =>
      (roles.data ?? []).filter(
        (role) => role.assignable && role.scope !== 'SYSTEM' && !isManagerRole(role),
      ),
    [roles.data],
  );

  const selectedRole = grantableRoles.find((role) => role.id === roleId);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    setFieldErrors({});
    setFormError(undefined);

    const [kind, id] = subject.split(':');
    try {
      const created = await grant.mutateAsync({
        roleId: selectedRole?.id ?? '',
        userId: kind === 'user' ? id : null,
        teamId: kind === 'team' ? id : null,
        projectId: null,
      });
      onGranted(created);
      onClose();
    } catch (error) {
      // The server keys its messages by the INPUT schema's field names, so `roleId` lands on the
      // role select and `userId`/`teamId` both land on the one subject control the form has.
      if (error instanceof ApiError && error.fieldErrors) {
        const landed: Record<string, string> = {};
        for (const [field, messages] of Object.entries(error.fieldErrors)) {
          landed[field === 'teamId' ? 'userId' : field] = messages.join(' ');
        }
        if (Object.keys(landed).length > 0) {
          setFieldErrors(landed);
          return;
        }
      }
      setFormError(describeError(error).body);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" data-testid={TestId}>
        <form onSubmit={submit} noValidate aria-busy={grant.isPending}>
          <DialogHeader>
            <DialogTitle>Grant a role</DialogTitle>
          </DialogHeader>

          <div className="mt-4 flex flex-col gap-4">
            {formError && (
              <div data-testid={`${TestId}.Error`}>
                <Banner tone="bad">
                  <span role="alert">{formError}</span>
                </Banner>
              </div>
            )}

            <Field
              label="Role"
              htmlFor="grant-role"
              error={fieldErrors.roleId}
              help={
                selectedRole?.scope === 'PROJECT'
                  ? `Applies to every project, including ones created later. A role granted on a project replaces it there. ${selectedRole.description}`
                  : (selectedRole?.description ??
                    'Company roles, or Member on every project. Roles on one project are granted on its People screen.')
              }
            >
              <NativeSelect
                id="grant-role"
                value={roleId}
                onChange={(event) => setRoleId(event.target.value)}
                data-testid={`${TestId}.Role`}
              >
                <option value="">Choose a role</option>
                {grantableRoles.map((role) => (
                  <option key={role.id} value={role.id}>
                    {role.scope === 'PROJECT'
                      ? `${roleLabels[role.name]} (on every project)`
                      : roleLabels[role.name]}
                  </option>
                ))}
              </NativeSelect>
            </Field>

            <Field
              label="To"
              htmlFor="grant-subject"
              error={fieldErrors.userId}
              help="A team grant reaches everyone in it — including people who join later."
            >
              <NativeSelect
                id="grant-subject"
                value={subject}
                onChange={(event) => setSubject(event.target.value)}
                data-testid={`${TestId}.Subject`}
              >
                <option value="">Choose a person or a team</option>
                {(users.data ?? []).map((user) => (
                  <option key={user.id} value={`user:${user.id}`}>
                    {user.displayName}
                  </option>
                ))}
                {(teams.data ?? []).map((team) => (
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
            <PermissionGate projectId="company" permission="company:members">
              {({ allowed }) => (
                <Button
                  type="submit"
                  variant="primary"
                  disabled={!allowed || grant.isPending || !roleId || !subject}
                  data-testid={`${TestId}.Submit`}
                >
                  {grant.isPending ? 'Granting…' : 'Grant role'}
                </Button>
              )}
            </PermissionGate>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
