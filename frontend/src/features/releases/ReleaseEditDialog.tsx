import { useState } from 'react';
import { useUpdateRelease } from '../../api/queries';
import type { Release } from '../../api/types';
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
  Textarea,
} from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { toast } from '../../notifications/toast';
import { useReturnFocus } from '../settings/useReturnFocus';

const TEST_ID = 'Release.Edit';

/**
 * Edit the open release's version, target date and description (`project:contribute`).
 *
 * The version is unique within the stack, so a taken one comes back as a `409`/`422` whose `detail`
 * names it; it is shown as the server wrote it, on the form, and the dialog stays open. A blank date
 * is sent as `null`, which clears it: the contract's spelling of "no target date".
 */
export function ReleaseEditDialog({
  projectId,
  release,
  onClose,
}: {
  projectId: string;
  release: Release;
  onClose: () => void;
}) {
  const update = useUpdateRelease(projectId);
  const returnFocus = useReturnFocus();
  const [version, setVersion] = useState(release.version);
  const [targetDate, setTargetDate] = useState(release.targetDate ?? '');
  const [description, setDescription] = useState(release.description ?? '');
  const [versionError, setVersionError] = useState<string | null>(null);

  const submit = () => {
    if (version.trim() === '') {
      setVersionError('Give it a version.');
      return;
    }
    setVersionError(null);
    update.mutate(
      {
        releaseId: release.id,
        input: {
          version: version.trim(),
          targetDate: targetDate === '' ? null : targetDate,
          description: description.trim() === '' ? null : description.trim(),
        },
      },
      {
        onSuccess: () => {
          toast('Release saved', { variant: 'success' });
          onClose();
        },
      },
    );
  };

  return (
    <Dialog open onOpenChange={(next: boolean) => !next && onClose()}>
      <DialogContent className="max-w-md" onCloseAutoFocus={returnFocus}>
        <DialogHeader>
          <DialogTitle>{`Edit ${release.stackName} ${release.version}`}</DialogTitle>
          <DialogDescription>
            While the release is open its version and date are yours to keep right. Once it is cut
            they are what testers and CI were told.
          </DialogDescription>
        </DialogHeader>
        <form
          className="mt-4 flex flex-col gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            submit();
          }}
        >
          {update.error && (
            <Banner tone="bad" data-testid={`${TEST_ID}.Error`}>
              <span role="alert">{refusalText(update.error)}</span>
            </Banner>
          )}
          <Field
            label="Version"
            htmlFor="release-edit-version"
            help="Compared segment by segment — 1.10 comes after 1.9."
            error={versionError ?? undefined}
          >
            <Input
              id="release-edit-version"
              value={version}
              autoFocus
              className="font-mono"
              onChange={(event) => setVersion(event.target.value)}
              data-testid={`${TEST_ID}.Version`}
            />
          </Field>
          <Field
            label="Target date"
            htmlFor="release-edit-target"
            help="Optional. The roadmap and the calendar draw an open release only when it has one."
          >
            <Input
              id="release-edit-target"
              type="date"
              value={targetDate}
              onChange={(event) => setTargetDate(event.target.value)}
              data-testid={`${TEST_ID}.TargetDate`}
            />
          </Field>
          <Field label="Description" htmlFor="release-edit-description">
            <Textarea
              id="release-edit-description"
              rows={3}
              value={description}
              onChange={(event) => setDescription(event.target.value)}
              data-testid={`${TEST_ID}.Description`}
            />
          </Field>
          <DialogFooter>
            <Button variant="quiet" type="button" onClick={onClose} data-testid={`${TEST_ID}.Cancel`}>
              Cancel
            </Button>
            <Button
              variant="primary"
              type="submit"
              disabled={update.isPending}
              data-testid={`${TEST_ID}.Save`}
            >
              Save
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
