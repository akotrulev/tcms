import { zodResolver } from '@hookform/resolvers/zod';
import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { z } from 'zod';
import { ApiError } from '../../api/client';
import { useCreateCiCredential } from '../../api/queries';
import type { IssuedCiCredential } from '../../api/types';
import { CopyField } from '../../components/CopyField';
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
import { HALF_FILLED_DATETIME, isHalfFilled } from '../../lib/dateInput';
import { describeError } from '../../lib/describeError';
import { useReturnFocus } from './useReturnFocus';

/** Mirrors `CiCredentialInput` in the contract. */
const CredentialSchema = z.object({
  name: z
    .string()
    .trim()
    .min(1, 'Name the credential.')
    .max(100, 'Keep the name to 100 characters or fewer.'),
  expiresAt: z.string(),
});

type CredentialForm = z.infer<typeof CredentialSchema>;

const TestId = 'CiCredential';

/**
 * Creates a CI credential and shows its secret once (034 S5).
 *
 * The same shape as `IssueTokenDialog`, for its reason: nothing can answer with the secret again,
 * so the form is replaced by it in place, Escape and a click outside are refused, and the only exit
 * unmounts the component that holds it.
 */
export function CreateCiCredentialDialog({
  projectId,
  onClose,
}: {
  projectId: string;
  onClose: () => void;
}) {
  const create = useCreateCiCredential(projectId);
  const returnFocus = useReturnFocus();
  const [issued, setIssued] = useState<IssuedCiCredential | null>(null);
  const {
    register,
    handleSubmit,
    setError,
    formState: { errors },
  } = useForm<CredentialForm>({
    resolver: zodResolver(CredentialSchema),
    defaultValues: { name: '', expiresAt: '' },
    mode: 'onBlur',
  });

  const submit = handleSubmit(async (values, event) => {
    if (isHalfFilled(event?.target, 'ci-credential-expires')) {
      setError('expiresAt', { type: 'validate', message: HALF_FILLED_DATETIME });
      return;
    }
    try {
      setIssued(
        await create.mutateAsync({
          name: values.name,
          // `datetime-local` is the browser's wall clock; the contract wants an instant.
          expiresAt: values.expiresAt ? new Date(values.expiresAt).toISOString() : null,
        }),
      );
    } catch (error) {
      let landed = false;
      if (error instanceof ApiError && error.fieldErrors) {
        for (const [field, messages] of Object.entries(error.fieldErrors)) {
          if (field === 'name' || field === 'expiresAt') {
            setError(field, { type: 'server', message: messages.join(' ') });
            landed = true;
          }
        }
      }
      if (!landed) setError('root', { type: 'server', message: describeError(error).body });
    }
  });

  if (issued) {
    return (
      <Dialog open>
        <DialogContent
          className="max-w-lg"
          onEscapeKeyDown={(event) => event.preventDefault()}
          onInteractOutside={(event) => event.preventDefault()}
          onCloseAutoFocus={returnFocus}
          data-testid={`${TestId}.Secret`}
        >
          <DialogHeader>
            <DialogTitle>Copy the secret for {issued.name}</DialogTitle>
          </DialogHeader>
          <div className="mt-4 flex flex-col gap-4">
            <Banner tone="warn">
              <span role="alert">
                This is the only time the secret is shown. Store it in your CI system now — it
                cannot be shown again.
              </span>
            </Banner>
            <CopyField label="Secret" value={issued.secret} testId={`${TestId}.Secret`} />
          </div>
          <DialogFooter>
            <Button variant="primary" onClick={onClose} data-testid={`${TestId}.Done`}>
              Done
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    );
  }

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-lg" onCloseAutoFocus={returnFocus} data-testid={TestId}>
        <form onSubmit={submit} noValidate aria-busy={create.isPending}>
          <DialogHeader>
            <DialogTitle>Create a CI credential</DialogTitle>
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
              label="Name"
              htmlFor="ci-credential-name"
              error={errors.name?.message}
              help="What this is for — “Nightly regression”. It works while you can manage this project’s people."
            >
              <Input
                id="ci-credential-name"
                autoComplete="off"
                autoFocus
                aria-invalid={!!errors.name}
                data-testid={`${TestId}.Name`}
                {...register('name')}
              />
            </Field>
            <Field
              label="Expires"
              htmlFor="ci-credential-expires"
              error={errors.expiresAt?.message}
              help="Optional. Left empty, it lasts until it is revoked."
            >
              <Input
                id="ci-credential-expires"
                type="datetime-local"
                aria-invalid={!!errors.expiresAt}
                data-testid={`${TestId}.Expires`}
                {...register('expiresAt')}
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
              disabled={create.isPending}
              data-testid={`${TestId}.Submit`}
            >
              {create.isPending ? 'Creating…' : 'Create'}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
