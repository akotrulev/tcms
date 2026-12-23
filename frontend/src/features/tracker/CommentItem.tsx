/**
 * One comment: Markdown with its files, "edited · time", and what this caller may do to it.
 *
 * Editing is the author's alone, whatever anybody else holds. Deleting is the author's with
 * `project:contribute`, or anybody's with `project:settings`.
 */
import { useCallback, useRef, useState } from 'react';
import { useUpdateIssueComment } from '../../api/queries';
import type { Attachment, IssueComment } from '../../api/types';
import { useCurrentUserId } from '../../auth/useAuth';
import { useCan } from '../../auth/useCan';
import { FileList } from '../../components/FileList';
import { MarkdownEditor } from '../../components/MarkdownEditor';
import { MarkdownText } from '../../components/MarkdownText';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { commentAuthor, formatDateTime } from '../../lib/format';
import { RemoveFileButton } from './RemoveFileButton';

const NO_FILES: Attachment[] = [];

export function CommentItem({
  issueKey,
  projectId,
  comment,
  testId,
  findingFiles = NO_FILES,
  onDelete,
}: {
  issueKey: string;
  projectId: string;
  comment: IssueComment;
  testId: string;
  /** Shown where the text names one; only the comment's own files are offered for removal. */
  findingFiles?: Attachment[];
  onDelete: (comment: IssueComment) => void;
}) {
  const me = useCurrentUserId();
  const gate = useCan(projectId);
  const update = useUpdateIssueComment(issueKey);
  const [draft, setDraft] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  // True once an edit has closed, so that the Edit button takes the focus back.
  const [closed, setClosed] = useState(false);
  const row = useRef<HTMLLIElement>(null);

  const mine = me !== undefined && comment.author?.id === me;
  const mayEdit = mine && gate.can('issue:write');
  const mayDelete = gate.can('project:settings') || (mine && gate.can('project:contribute'));
  const named = `comment by ${commentAuthor(comment)}, ${formatDateTime(comment.createdAt)}`;

  const readable = [
    ...comment.attachments,
    ...findingFiles.filter((file) => !comment.attachments.some((own) => own.id === file.id)),
  ];
  const inText = useCallback(
    (file: Attachment) =>
      comment.attachments.some((own) => own.id === file.id) && (
        <RemoveFileButton
          issueKey={issueKey}
          projectId={projectId}
          attachment={file}
          testId="Comment.Remove"
          afterRemove={row}
        />
      ),
    [issueKey, projectId, comment.attachments],
  );
  const inList = useCallback(
    (file: Attachment) => (
      <RemoveFileButton
        issueKey={issueKey}
        projectId={projectId}
        attachment={file}
        testId="Comment.Files.Remove"
        afterRemove={row}
      />
    ),
    [issueKey, projectId],
  );

  const close = () => {
    setDraft(null);
    setClosed(true);
    update.reset();
  };

  const save = (event: React.FormEvent) => {
    event.preventDefault();
    const body = (draft ?? '').trim();
    // Saving what is already there would mark the comment "edited" for nothing.
    if (body === comment.body.trim()) return close();
    update.mutate({ commentId: comment.id, body }, { onSuccess: close });
  };

  return (
    <li ref={row} tabIndex={-1} data-testid={testId} className="min-w-0 py-3.5 first:pt-0 last:pb-0">
      <div className="flex flex-wrap items-center gap-2">
        <strong className="text-[12.5px] font-semibold text-ink">{commentAuthor(comment)}</strong>
        <span className="text-[11px] text-ink-4">{formatDateTime(comment.createdAt)}</span>
        {comment.editedAt && (
          <span className="text-[11px] text-ink-4" data-testid="Comment.Edited">
            edited · {formatDateTime(comment.editedAt)}
          </span>
        )}
        <span className="ml-auto flex gap-1">
          {mayEdit && draft === null && (
            <Button
              size="sm"
              variant="quiet"
              autoFocus={closed}
              aria-label={`Edit ${named}`}
              onClick={() => setDraft(comment.body)}
              data-testid="Comment.Edit"
            >
              Edit
            </Button>
          )}
          {mayDelete && (
            <Button
              size="sm"
              variant="quiet"
              aria-label={`Delete ${named}`}
              onClick={() => onDelete(comment)}
              data-testid="Comment.Delete"
            >
              Delete
            </Button>
          )}
        </span>
      </div>

      <div className="mt-1">
        {draft === null ? (
          <MarkdownText text={comment.body} attachments={readable} actions={inText} />
        ) : (
          <form className="flex flex-col gap-2" onSubmit={save}>
            <MarkdownEditor
              value={draft}
              onChange={setDraft}
              onBusyChange={setUploading}
              projectId={projectId}
              testId="Comment.Edit"
              label="Edit your comment"
              autoFocus
            />
            {update.isError && (
              <p role="alert" className="m-0 text-[12px] text-[color:var(--color-failed)]">
                {describeError(update.error).body}
              </p>
            )}
            <div className="flex justify-end gap-2">
              <Button size="sm" variant="quiet" onClick={close} data-testid="Comment.Edit.Cancel">
                Cancel
              </Button>
              <Button
                type="submit"
                size="sm"
                variant="primary"
                disabled={uploading || update.isPending || draft.trim() === ''}
                data-testid="Comment.Edit.Save"
              >
                {update.isPending ? 'Saving…' : 'Save'}
              </Button>
            </div>
          </form>
        )}
      </div>

      <FileList
        attachments={comment.attachments}
        text={comment.body}
        actions={inList}
        testId="Comment.Files"
      />
    </li>
  );
}
