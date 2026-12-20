/** Confirms deleting one comment, naming whose it is, when it was posted and what goes with it. */
import { useRef, type RefObject } from 'react';
import type { IssueComment } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '../../components/ui';
import { commentAuthor, formatDateTime, plural } from '../../lib/format';
import { useReturnFocus } from '../settings/useReturnFocus';

export function DeleteCommentDialog({
  comment,
  afterDelete,
  onCancel,
  onConfirm,
}: {
  comment: IssueComment;
  /** Takes the focus once the comment is gone, along with the button that opened this. */
  afterDelete: RefObject<HTMLElement | null>;
  onCancel: () => void;
  onConfirm: () => void;
}) {
  const me = useCurrentUserId();
  const returnFocus = useReturnFocus();
  const confirmed = useRef(false);
  const whose =
    me !== undefined && comment.author?.id === me ? 'your' : `${commentAuthor(comment)}’s`;
  const files = comment.attachments.length;

  return (
    <Dialog open onOpenChange={(open) => !open && onCancel()}>
      <DialogContent
        className="max-w-sm"
        data-testid="Comment.Delete.Dialog"
        onCloseAutoFocus={(event) => {
          if (!confirmed.current) return returnFocus(event);
          event.preventDefault();
          afterDelete.current?.focus();
        }}
      >
        <DialogHeader>
          <DialogTitle>Delete {whose} comment?</DialogTitle>
          <DialogDescription>
            Posted {formatDateTime(comment.createdAt)}.{' '}
            {files > 0 && `Its ${plural(files, 'file')} will be deleted with it. `}
            This cannot be undone.
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="quiet" onClick={onCancel}>
            Cancel
          </Button>
          <Button
            variant="danger"
            onClick={() => {
              confirmed.current = true;
              onConfirm();
            }}
            data-testid="Comment.Delete.Confirm"
          >
            Delete comment
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
