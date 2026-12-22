import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import {
  Button,
  Dialog,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
  Textarea,
} from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { useCurrentUserId } from '../../auth/useAuth';
import { useModules } from '../../auth/useModules';
import { zodResolver } from '@hookform/resolvers/zod';
import { useEffect, useState, type ChangeEvent } from 'react';
import { useController, useForm } from 'react-hook-form';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import { useClients, useCreateProject, useUsers } from '../../api/queries';
import { useCanInCompany } from '../../auth/useCan';
import type { Project } from '../../api/types';
import { describeError } from '../../lib/describeError';

/**
 * Creating a project — the affordance that ends "a provisioned company plus hand-written SQL".
 *
 * Until this dialog existed, the only way to get a second project into a company was an operator
 * with a psql prompt: `provision-company` takes an *optional first* project and nothing else
 * created one. Three backend slices in a row named it as the blocker, and two of them skipped
 * their live browser pass because of it.
 *
 * ## The key is typed, and the form says so before the server does
 *
 * Every other identifier in this product is allocated (`TC-1`, `TS-2`). A project key is not: it
 * is a short label a person chooses and then reads back in URLs. The rules are mirrored here so a
 * typo is answered without a round trip — and the mirror is deliberately *only* the format. Whether
 * a key is already taken is a fact only the server has, so that message arrives from the server and
 * lands on the same input through `errors.key`.
 *
 * The field is upper-cased **as the user types**, where they can see it happen. The server refuses
 * a lower-case key rather than correcting it, for a reason worth keeping on both sides: a save that
 * quietly stores something other than what was typed is a save whose result contradicts the form —
 * and the very next screen shows the key back.
 */

/** Mirrors `ck_project_key_format` in V1 and `ProjectInput.key`'s pattern in the contract. */
const KEY_PATTERN = /^[A-Z0-9]{2,10}$/;
/** Mirrors `ProjectEdit.MAX_NAME`. */
const MAX_NAME = 200;
const MAX_DESCRIPTION = 2000;

const ProjectSchema = z.object({
  key: z
    .string()
    .min(1, 'Enter a project key.')
    .regex(KEY_PATTERN, 'Use 2–10 upper-case letters or digits, like OLB.'),
  name: z
    .string()
    .min(1, 'Enter a project name.')
    .max(MAX_NAME, `Keep the name under ${MAX_NAME} characters.`),
  description: z.string().max(MAX_DESCRIPTION).optional(),
  /** Empty until somebody picks: the picker then shows, and sends, the caller. */
  firstManagerId: z.string().optional(),
});

type ProjectFormInput = z.infer<typeof ProjectSchema>;

const TestId = 'Projects.Create';

type FormField = 'key' | 'name' | 'description' | 'firstManagerId';

/**
 * Maps a rejected create onto the form.
 *
 * The server answers RFC-7807 with an `errors` map keyed by the *input schema's* field names, so
 * "another project already uses that key" lands on the key input — which is where the user's next
 * action is. A 403 has no field to land on and goes to the form-level alert through
 * `describeError`, the one place an error becomes user-facing copy.
 */
function applyServerError(
  error: unknown,
  setError: (field: FormField | 'root', message: string) => void,
) {
  if (error instanceof ApiError && error.fieldErrors) {
    let landed = false;
    for (const [field, messages] of Object.entries(error.fieldErrors)) {
      if (
        field === 'key'
        || field === 'name'
        || field === 'description'
        || field === 'firstManagerId'
      ) {
        setError(field, messages.join(' '));
        landed = true;
      }
    }
    if (landed) return;
  }
  setError('root', describeError(error).body);
}

export function ProjectCreateDialog({
  open,
  onClose,
  onCreated,
}: {
  open: boolean;
  onClose: () => void;
  onCreated: (project: Project) => void;
}) {
  const create = useCreateProject();

  /*
    018 Mc's Client field. `project:create` is held by Instance Admin and Company Admin, and
    `client:read` by those two plus Account Manager and Finance — so every caller who can reach this
    form can read the list, and the `enabled` gate never withholds it from somebody who could use
    it. It is there so a reader who cannot read clients never fires a 403 for a control they were
    never meant to see.

    The field renders only when the answer is non-empty: `project-new.html`'s own caption says
    *"Shown because clients exist. A company with none never sees this field, and its projects are
    not marked as missing one."*
  */
  const clientGate = useCanInCompany();
  const clientsOn = useModules().isOn('clients');
  const clients = useClients({ status: 'ACTIVE', enabled: clientsOn && clientGate.can('client:read') });
  const [clientId, setClientId] = useState('');
  const companyHasClients = clientsOn && (clients.data?.length ?? 0) > 0;

  /*
    034: a project is created with its first Manager, prefilled with the caller. A caller who is no
    member of the company — an Instance Admin — is not in the list; nothing is prefilled and the
    field is left out, so the server grants nobody (D29).
  */
  const users = useUsers();
  const callerId = useCurrentUserId();
  const candidates = (users.data ?? []).filter((user) => user.status !== 'DEACTIVATED');
  const callerListed = candidates.some((user) => user.id === callerId);

  const {
    register,
    control,
    handleSubmit,
    setError,
    setFocus,
    setValue,
    formState: { errors },
  } = useForm<ProjectFormInput>({
    resolver: zodResolver(ProjectSchema),
    defaultValues: { key: '', name: '', description: '', firstManagerId: '' },
    mode: 'onBlur',
  });
  const { field: managerField } = useController({ control, name: 'firstManagerId' });
  const firstManagerId = managerField.value || (callerListed ? (callerId ?? '') : '');

  /*
    Focus only — no `reset`. The dialog is conditionally rendered by the picker, so it mounts fresh
    each time it opens and `defaultValues` already carries the right values. Resetting here with a
    `defaults` object built by the caller is what wiped the suite dialog's server errors before
    anyone could read them (handoff §30): correct types, wrong runtime graph, both gates green.
  */
  useEffect(() => {
    if (open) setFocus('key');
  }, [open, setFocus]);

  const submit = handleSubmit(async (values) => {
    try {
      const created = await create.mutateAsync({
        key: values.key.trim(),
        name: values.name.trim(),
        description: values.description?.trim() || null,
        // `null`, not omitted: "internal" is a real answer and the common one (scope D1 rule 1).
        clientId: clientsOn && clientId !== '' ? clientId : null,
        ...(firstManagerId ? { firstManagerId } : {}),
      });
      onCreated(created);
      onClose();
    } catch (error) {
      applyServerError(error, (field, message) => setError(field, { type: 'server', message }));
    }
  });

  return (
    <Dialog open={open} onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" data-testid={TestId}>
      <form onSubmit={submit} noValidate aria-busy={create.isPending}>
        <DialogHeader>
          <DialogTitle>New project</DialogTitle>
        </DialogHeader>
        <div className="mt-4 flex flex-col gap-4">
            {errors.root && (
              <div data-testid={`${TestId}.Error`}>
            <Banner tone="bad"><span role="alert">
                {errors.root.message}
              </span></Banner>
          </div>
            )}
            <Field
              label="Key"
              htmlFor="project-key"
              error={errors.key?.message}
              help="Short, upper-case, and permanent — OLB, MOB."
            >
              <Input
                id="project-key"
                required
                autoComplete="off"
                aria-invalid={!!errors.key}
                maxLength={10}
                data-testid={`${TestId}.Key`}
                {...register('key', {
                  // Upper-cased where the user can see it, rather than silently on the server. The
                  // cursor stays put because the value is the same length either way.
                  onChange: (event: ChangeEvent<HTMLInputElement>) =>
                    setValue('key', event.target.value.toUpperCase()),
                })}
              />
            </Field>
            <Field
              label="Name"
              htmlFor="project-name"
              error={errors.name?.message}
              help="The whole product or engagement — not a feature area."
            >
              <Input
                id="project-name"
                required
                autoComplete="off"
                aria-invalid={!!errors.name}
                maxLength={MAX_NAME}
                data-testid={`${TestId}.Name`}
                {...register('name')}
              />
            </Field>
            <Field
              label="First Manager"
              htmlFor="project-first-manager"
              error={errors.firstManagerId?.message}
              help={
                users.isError
                  ? 'The company’s people could not be loaded, so you will be its first Manager.'
                  : 'Manages the project’s people and settings. You can change this later.'
              }
            >
              <NativeSelect
                id="project-first-manager"
                disabled={users.isPending || users.isError}
                aria-invalid={!!errors.firstManagerId}
                data-testid="ProjectCreate.FirstManager"
                name={managerField.name}
                ref={managerField.ref}
                onBlur={managerField.onBlur}
                onChange={managerField.onChange}
                value={firstManagerId}
              >
                {!callerListed && (
                  <option value="">{users.isPending ? 'Loading people…' : 'Nobody yet'}</option>
                )}
                {candidates.map((user) => (
                  <option key={user.id} value={user.id}>
                    {user.displayName}
                  </option>
                ))}
              </NativeSelect>
            </Field>
            {companyHasClients && (
              <Field
                label="Client"
                htmlFor="project-client"
                help="Who this project is for. “None (internal)” is a value, not a gap."
              >
                <select
                  id="project-client"
                  className="w-full rounded-md border border-line bg-panel px-2.5 py-1.5 text-[13px] text-ink"
                  value={clientId}
                  onChange={(event) => setClientId(event.target.value)}
                  data-testid={`${TestId}.Client`}
                >
                  <option value="">None (internal)</option>
                  {(clients.data ?? []).map((client) => (
                    <option key={client.id} value={client.id}>
                      {client.name}
                    </option>
                  ))}
                </select>
              </Field>
            )}
            <Field
              label="Description"
              htmlFor="project-description"
              error={errors.description?.message}
              help="Optional."
            >
              <Textarea
                id="project-description"
                rows={2}
                aria-invalid={!!errors.description}
                data-testid={`${TestId}.Description`}
                {...register('description')}
              />
            </Field>
          </div>
        <DialogFooter>
          <Button onClick={onClose} data-testid={`${TestId}.Cancel`}>
            Cancel
          </Button>
          <Button
            type="submit"
            variant="primary"
            disabled={create.isPending}
            data-testid={`${TestId}.Submit`}
          >
            {create.isPending ? 'Creating…' : 'Create project'}
          </Button>
        </DialogFooter>
      </form>
    </DialogContent>
    </Dialog>
  );
}
