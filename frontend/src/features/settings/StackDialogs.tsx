import { useState } from 'react';
import { useArchiveStack, useCreateStack, useDeleteStack, useUpdateStack } from '../../api/queries';
import type { Stack } from '../../api/types';
import { Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
} from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { useReturnFocus } from './useReturnFocus';

const TEST_ID = 'Stacks';

/** Add a stack: a name, and the version its first open release starts at (`1.0.0` if left). */
export function AddStackDialog({ projectId, onClose }: { projectId: string; onClose: () => void }) {
  const create = useCreateStack(projectId);
  const returnFocus = useReturnFocus();
  const [name, setName] = useState('');
  const [firstVersion, setFirstVersion] = useState('1.0.0');
  const [nameError, setNameError] = useState<string | null>(null);

  const submit = () => {
    if (name.trim() === '') {
      setNameError('Give the stack a name.');
      return;
    }
    setNameError(null);
    create.mutate(
      { name: name.trim(), firstVersion: firstVersion.trim() === '' ? null : firstVersion.trim() },
      { onSuccess: onClose },
    );
  };

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-md" onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>Add a stack</DialogTitle>
          <DialogDescription>
            A stack is a product line — Backend, Frontend, Mobile. It starts with one open release.
          </DialogDescription>
        </DialogHeader>
        <form
          className="mt-4 flex flex-col gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            submit();
          }}
        >
          {create.error && (
            <Banner tone="bad" data-testid={`${TEST_ID}.Add.Error`}>
              <span role="alert">{refusalText(create.error)}</span>
            </Banner>
          )}
          <Field label="Name" htmlFor="stack-add-name" error={nameError ?? undefined}>
            <Input
              id="stack-add-name"
              value={name}
              maxLength={40}
              autoFocus
              onChange={(event) => setName(event.target.value)}
              data-testid={`${TEST_ID}.Add.Name`}
            />
          </Field>
          <Field
            label="First version"
            htmlFor="stack-add-version"
            help="The version of this stack's first open release."
          >
            <Input
              id="stack-add-version"
              value={firstVersion}
              onChange={(event) => setFirstVersion(event.target.value)}
              data-testid={`${TEST_ID}.Add.Version`}
            />
          </Field>
          <DialogFooter>
            <Button variant="quiet" type="button" onClick={onClose} data-testid={`${TEST_ID}.Add.Cancel`}>
              Cancel
            </Button>
            <Button
              variant="primary"
              type="submit"
              disabled={create.isPending}
              data-testid={`${TEST_ID}.Add.Save`}
            >
              Add stack
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

/** Rename, with the one consequence a Manager cannot see from here: CI results name stacks. */
export function RenameStackDialog({
  projectId,
  stack,
  onClose,
}: {
  projectId: string;
  stack: Stack;
  onClose: () => void;
}) {
  const rename = useUpdateStack(projectId);
  const returnFocus = useReturnFocus();
  const [name, setName] = useState(stack.name);
  const [nameError, setNameError] = useState<string | null>(null);

  const submit = () => {
    if (name.trim() === '') {
      setNameError('Give the stack a name.');
      return;
    }
    setNameError(null);
    rename.mutate({ stackId: stack.id, input: { name: name.trim() } }, { onSuccess: onClose });
  };

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-md" onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>{`Rename ${stack.name}`}</DialogTitle>
          <DialogDescription>
            The stack keeps its releases and its issues; only the name changes.
          </DialogDescription>
        </DialogHeader>
        <form
          className="mt-4 flex flex-col gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            submit();
          }}
        >
          <Banner tone="warn" data-testid={`${TEST_ID}.Rename.Warning`}>
            <span>
              CI results that name <strong>{stack.name}</strong> stop matching this stack until your
              CI is changed to send the new name.
            </span>
          </Banner>
          {rename.error && (
            <Banner tone="bad" data-testid={`${TEST_ID}.Rename.Error`}>
              <span role="alert">{refusalText(rename.error)}</span>
            </Banner>
          )}
          <Field label="Name" htmlFor="stack-rename-name" error={nameError ?? undefined}>
            <Input
              id="stack-rename-name"
              value={name}
              maxLength={40}
              autoFocus
              onChange={(event) => setName(event.target.value)}
              data-testid={`${TEST_ID}.Rename.Name`}
            />
          </Field>
          <DialogFooter>
            <Button
              variant="quiet"
              type="button"
              onClick={onClose}
              data-testid={`${TEST_ID}.Rename.Cancel`}
            >
              Cancel
            </Button>
            <Button
              variant="primary"
              type="submit"
              disabled={rename.isPending}
              data-testid={`${TEST_ID}.Rename.Save`}
            >
              Rename
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

/** Archive: names the stack, says what leaves the pickers, and shows the server's refusal inline. */
export function ArchiveStackDialog({
  projectId,
  stack,
  onClose,
}: {
  projectId: string;
  stack: Stack;
  onClose: () => void;
}) {
  const archive = useArchiveStack(projectId);
  const returnFocus = useReturnFocus();

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-md" onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>{`Archive ${stack.name}?`}</DialogTitle>
          <DialogDescription>
            It leaves the pickers and the main release groups. Its old releases stay under
            &ldquo;Archived stacks&rdquo;, and unarchiving opens a new release.
          </DialogDescription>
        </DialogHeader>
        {archive.error && (
          <Banner tone="bad" className="mt-4" data-testid={`${TEST_ID}.Archive.Error`}>
            <span role="alert">{refusalText(archive.error)}</span>
          </Banner>
        )}
        <DialogFooter>
          <Button variant="quiet" onClick={onClose} data-testid={`${TEST_ID}.Archive.Cancel`}>
            Cancel
          </Button>
          <Button
            variant="danger"
            disabled={archive.isPending}
            onClick={() => archive.mutate(stack.id, { onSuccess: onClose })}
            data-testid={`${TEST_ID}.Archive.Confirm`}
          >
            Archive stack
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/** Delete: only offered for a stack no issue is on; history can still refuse it. */
export function DeleteStackDialog({
  projectId,
  stack,
  onClose,
}: {
  projectId: string;
  stack: Stack;
  onClose: () => void;
}) {
  const remove = useDeleteStack(projectId);
  const returnFocus = useReturnFocus();

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-md" onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>{`Delete ${stack.name}?`}</DialogTitle>
          <DialogDescription>
            The stack and its empty open release are removed. A stack an issue has ever carried
            cannot be deleted — archive it instead.
          </DialogDescription>
        </DialogHeader>
        {remove.error && (
          <Banner tone="bad" className="mt-4" data-testid={`${TEST_ID}.Delete.Error`}>
            <span role="alert">{refusalText(remove.error)}</span>
          </Banner>
        )}
        <DialogFooter>
          <Button variant="quiet" onClick={onClose} data-testid={`${TEST_ID}.Delete.Cancel`}>
            Cancel
          </Button>
          <Button
            variant="danger"
            disabled={remove.isPending}
            onClick={() => remove.mutate(stack.id, { onSuccess: onClose })}
            data-testid={`${TEST_ID}.Delete.Confirm`}
          >
            Delete stack
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
