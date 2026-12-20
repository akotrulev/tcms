import type { Role } from '../../api/types';
import { Badge } from '../../components/kit';
import { roleLabels } from '../../lib/labels';
import {
  allPermissions,
  groupByArea,
  holdsEveryPermission,
  permissionLabels,
} from '../../lib/permissions';

/**
 * "What each role can do": the six roles a person holds and the two a credential carries, each in
 * plain words.
 *
 * The rows are the catalogue the server served, worded by `permissionLabels`, so there is nothing
 * to drift: a permission added to a role appears here, and one it lacks does not. The credential
 * kinds are listed beside the roles because "what can our pipeline do?" is the same question, and
 * they are marked so nobody looks for them in a grant form.
 */
export function RoleReference({ roles, testId }: { roles: readonly Role[]; testId: string }) {
  const order = Object.keys(roleLabels);
  const shown = [...roles].sort((a, b) => order.indexOf(a.name) - order.indexOf(b.name));

  return (
    <div className="flex flex-col">
      {shown.map((role) => (
        <div
          key={role.id}
          className="border-b border-line py-3.5 last:border-b-0"
          data-testid={`${testId}.Item`}
        >
          <div className="mb-1 flex flex-wrap items-center gap-2">
            <h3 className="text-[13.5px] font-semibold text-ink">{roleLabels[role.name]}</h3>
            {/* A ceiling a token carries, as opposed to a role somebody is granted. */}
            <Badge tone="plain">
              {role.assignable ? role.scope.toLowerCase() : 'credential'}
            </Badge>
          </div>

          <p className="mb-2 max-w-[74ch] text-[12.5px] leading-[1.55] text-ink-3">{role.description}</p>

          {/* Coverage is derived from the catalogue, never a sentinel: a gap renders as a gap. */}
          {holdsEveryPermission(role.permissions) ? (
            <Badge tone="failed" data-testid={`${testId}.AllPermissions`}>
              every permission ({allPermissions.length})
            </Badge>
          ) : (
            <dl className="m-0 flex flex-col gap-1.5" data-testid={`${testId}.Permissions`}>
              {groupByArea(role.permissions).map((group) => (
                <div key={group.area} className="flex items-baseline gap-2">
                  <dt className="w-[96px] shrink-0 text-[11.5px] text-ink-4">{group.label}</dt>
                  <dd className="m-0 text-[12.5px] leading-[1.55] text-ink-2">
                    {group.permissions.map((permission) => permissionLabels[permission]).join('; ')}
                  </dd>
                </div>
              ))}
            </dl>
          )}
        </div>
      ))}
    </div>
  );
}
