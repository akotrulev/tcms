import { zodResolver } from '@hookform/resolvers/zod';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import { useInviteToProject } from '../../api/queries';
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
} from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { roleLabels } from '../../lib/labels';
import { toast } from '../../notifications/toast';
import { useReturnFocus } from './useReturnFocus';

/** Mirrors `ProjectInvitationInput` in the contract. */
const InviteSchema = z.object({
  // As permissive as the server's own check: a stricter pattern refuses addresses that work.
  email: z
    .string()
    .min(1, 'Enter the email address to invite.')
    .max(320, 'That email address is too long.')
    .regex(/^[^@\s]+@[^@\s]+\.[^@\s]+$/, 'Enter a valid email address.'),
  displayName: z
    .string()
    .trim()
    .min(1, 'Enter the name to show for this person.')
    .max(200, 'Keep the name to 200 characters or fewer.'),
});

type InviteForm = z.infer<typeof InviteSchema>;

const TestId = 'InvitePerson';

/**
 * Invites somebody by email straight onto a project, as Member (034 S3).
 *
 * The answer is the same for a new address and one that has an account, so nothing here says which
 * it was. It names the role the grant carries, because inviting a Manager leaves them Manager.
 */
export function InvitePersonDialog({
  projectId,
  onClose,
}: {
  projectId: string;
  onClose: () => void;
}) {
  const invite = useInviteToProject(projectId);
  const returnFocus = useReturnFocus();
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<InviteForm>({
    resolver: zodResolver(InviteSchema),
    defaultValues: { email: '', displayName: '' },
    mode: 'onBlur',
  });

  const submit = handleSubmit(async (values) => {
    try {
      const invited = await invite.mutateAsync({
        email: values.email.trim(),
        displayName: values.displayName,
      });
      const role = roleLabels[invited.role.name];
      toast(
        invited.status === 'INVITED'
          ? `${values.displayName} is invited, as ${role}.`
          : `${values.displayName} is on this project as ${role}.`,
        { variant: 'success' },
      );
      onClose();
    } catch (error) {
      let landed = false;
      if (error instanceof ApiError && error.fieldErrors) {
        for (const [field, messages] of Object.entries(error.fieldErrors)) {
          if (field === 'email' || field === 'displayName') {
            setError(field, { type: 'server', message: messages.join(' ') });
            landed = true;
          }
        }
      }
      if (!landed) setError('root', { type: 'server', message: describeError(error).body });
    }
  });

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" onCloseAutoFocus={returnFocus} data-testid={TestId}>
        <form onSubmit={submit} noValidate aria-busy={invite.isPending}>
          <DialogHeader>
            <DialogTitle>Invite by email</DialogTitle>
          </DialogHeader>

          <div className="mt-4 flex flex-col gap-4">
            {errors.root && (
              <div data-testid={`${TestId}.Error`}>
                <Banner tone="bad">
                  <span role="alert">{errors.root.message}</span>
                </Banner>
              </div>
            )}
            <Field
              label="Email"
              htmlFor="invite-person-email"
              error={errors.email?.message}
              help="They join the company and this project as Member, and see no other project."
            >
              <Input
                id="invite-person-email"
                type="email"
                autoComplete="off"
                autoFocus
                aria-invalid={!!errors.email}
                data-testid={`${TestId}.Email`}
                {...register('email')}
              />
            </Field>
            <Field
              label="Name"
              htmlFor="invite-person-name"
              error={errors.displayName?.message}
              help="What this company calls them."
            >
              <Input
                id="invite-person-name"
                autoComplete="off"
                aria-invalid={!!errors.displayName}
                data-testid={`${TestId}.Name`}
                {...register('displayName')}
              />
            </Field>
          </div>

          <DialogFooter>
            <Button variant="quiet" onClick={onClose} data-testid={`${TestId}.Cancel`}>
              Cancel
            </Button>
            <Button
              type="submit"
              variant="primary"
              disabled={invite.isPending}
              data-testid={`${TestId}.Submit`}
            >
              {invite.isPending ? 'Sending…' : 'Send invitation'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
