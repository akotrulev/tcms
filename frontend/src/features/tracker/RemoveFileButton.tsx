/**
 * Remove one of an issue's files, for whoever may: its uploader, holding `project:contribute`, or
 * anybody holding `project:settings`. Offered to nobody else, and confirmed by the file's name.
 */
import { useRef, useState, type RefObject } from 'react';
import { useRemoveIssueFile } from '../../api/queries';
import type { Attachment } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { useCan } from '../../auth/useCan';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from '../../components/ui';
import { toast } from '../../notifications/toast';

interface RemoveFileProps {
  projectId: string;
  attachment: Attachment;
  testId: string;
  /** Takes the focus once the file is gone, along with the button that opened the dialog. */
  afterRemove: RefObject<HTMLElement | null>;
}

export function RemoveFileButton({ issueKey, ...file }: RemoveFileProps & { issueKey: string }) {
  const remove = useRemoveIssueFile(issueKey);
  return <FileRemoveButton {...file} remove={remove.mutateAsync} />;
}

/** The button and its confirmation, for a file whose owner says how it is removed. */
export function FileRemoveButton({
  projectId,
  attachment,
  testId,
  afterRemove,
  remove,
  consequence = 'The file is deleted for everyone. Text that shows it will read “File removed”.',
}: RemoveFileProps & {
  remove: (attachmentId: string) => Promise<unknown>;
  /** What the confirmation says goes with the file. */
  consequence?: string;
}) {
  const me = useCurrentUserId();
  const gate = useCan(projectId);
  const [open, setOpen] = useState(false);
  const confirmed = useRef(false);
  const own = me !== undefined && attachment.uploadedBy?.id === me;

  if (!gate.can('project:settings') && !(own && gate.can('project:contribute'))) return null;

  const confirm = () => {
    confirmed.current = true;
    setOpen(false);
    remove(attachment.id).then(
      () => toast('File removed', { variant: 'success' }),
      // The refusal is put back on screen by the hook and said by the global notification.
      () => {},
    );
  };

  return (
    <Dialog open={open} onOpenChange={setOpen}>
      <DialogTrigger asChild>
        <Button
          size="sm"
          variant="quiet"
          aria-label={`Remove ${attachment.filename}`}
          data-testid={testId}
        >
          Remove
        </Button>
      </DialogTrigger>
      <DialogContent
        className="max-w-sm"
        data-testid={`${testId}.Dialog`}
        onCloseAutoFocus={(event) => {
          if (!confirmed.current) return;
          confirmed.current = false;
          event.preventDefault();
          afterRemove.current?.focus();
        }}
      >
        <DialogHeader>
          <DialogTitle className="break-all">Remove {attachment.filename}?</DialogTitle>
          <DialogDescription>{consequence}</DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="quiet" onClick={() => setOpen(false)}>
            Cancel
          </Button>
          <Button variant="danger" onClick={confirm} data-testid={`${testId}.Confirm`}>
            Remove file
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
