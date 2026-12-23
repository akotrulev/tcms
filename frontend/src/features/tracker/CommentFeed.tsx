import { useRef, useState } from 'react';
import { useCreateIssueComment, useDeleteIssueComment, useIssueComments } from '../../api/queries';
import type { Attachment, IssueComment } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { MarkdownEditor } from '../../components/MarkdownEditor';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { toast } from '../../notifications/toast';
import { CommentItem } from './CommentItem';
import { DeleteCommentDialog } from './DeleteCommentDialog';

/**
 * `story.html`'s and `task.html`'s "Comments & history" — the comments half.
 *
 * **The history half is not rendered**, and the absence is a decision rather than an omission: the
 * mockups' feed mixes comments with system entries (*"status In Progress → In Review"*,
 * *"assignee unassigned → Dana Petrov"*), and this module publishes no activity endpoint. A feed
 * that showed only comments under a heading promising history would be the empty-versus-missing
 * confusion this product's own rules exist to prevent, so the panel is named for what it holds.
 *
 * The placeholder is the mockup's and it states the consequence: **watchers are notified.**
 * Commenting also *adds* the author as a watcher (story H8), which is why the write invalidates
 * the issue and not only this list — the watchers row is on the body above.
 *
 * The delete dialog and its write live here rather than in the row: the row is removed at once, and
 * would take both with it.
 *
 * Mount it under `key={issueKey}`: what is being typed belongs to one issue.
 */
export function CommentFeed({
  issueKey,
  projectId,
  testId = 'Issue.Comments',
  findingFiles,
}: {
  issueKey: string;
  projectId: string;
  testId?: string;
  /** Files a comment's text may name beside its own (plan 046). */
  findingFiles?: Attachment[];
}) {
  const comments = useIssueComments(issueKey);
  const post = useCreateIssueComment(issueKey);
  const remove = useDeleteIssueComment(issueKey);
  const [body, setBody] = useState('');
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [deleting, setDeleting] = useState<IssueComment | null>(null);
  const list = useRef<HTMLDivElement>(null);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (body.trim() === '') return;
    setError(null);
    try {
      await post.mutateAsync({ body: body.trim() });
      // Only what was sent is cleared: anything typed while it travelled stays.
      setBody((now) => (now === body ? '' : now));
    } catch (failure) {
      setError(describeError(failure).body);
    }
  };

  const confirmDelete = (comment: IssueComment) => {
    setDeleting(null);
    remove.mutateAsync(comment.id).then(
      () => toast('Comment deleted', { variant: 'success' }),
      // The hook puts the comment back and the global notification says why.
      () => {},
    );
  };

  return (
    <Panel title="Comments" testId={testId}>
      <div ref={list} tabIndex={-1} role="group" aria-label="Posted comments">
        <DataRegion
          testId={`${testId}.List`}
          state={{ ...comments, refetch: () => void comments.refetch() }}
          isEmpty={(rows) => rows.length === 0}
          empty={{
            kind: 'by-design',
            title: 'No comments yet',
            body: 'Anyone who can see this issue can say something about it.',
          }}
        >
          {(rows) => (
            <ol className="m-0 list-none divide-y divide-line-strong p-0">
              {rows.map((comment) => (
                <CommentItem
                  key={comment.id}
                  issueKey={issueKey}
                  projectId={projectId}
                  comment={comment}
                  testId={`${testId}.Item`}
                  findingFiles={findingFiles}
                  onDelete={setDeleting}
                />
              ))}
            </ol>
          )}
        </DataRegion>
      </div>

      <form onSubmit={submit} className="mt-4 flex flex-col gap-2 border-t border-line pt-3">
        <MarkdownEditor
          value={body}
          onChange={setBody}
          onBusyChange={setUploading}
          projectId={projectId}
          testId="Comment"
          label="Write a comment"
          placeholder="Write a comment — watchers are notified"
        />
        <div className="flex justify-end">
          {/*
            `issue:write`, which every project role holds (roles spec §A3). A reader who can see the
            work can say something about it without being able to change it, which is the whole point
            of the separate key — so gating this on anything wider would be a second, wrong copy of
            the catalogue.
          */}
          <PermissionGate projectId={projectId} permission="issue:write">
            {({ allowed }) => (
              <Button
                type="submit"
                variant="primary"
                size="sm"
                disabled={!allowed || uploading || post.isPending}
                data-testid={`${testId}.Post`}
              >
                {post.isPending ? 'Posting…' : 'Comment'}
              </Button>
            )}
          </PermissionGate>
        </div>
        {error && (
          <p role="alert" className="m-0 text-[12px] text-[color:var(--color-failed)]">
            {error}
          </p>
        )}
      </form>

      {deleting && (
        <DeleteCommentDialog
          comment={deleting}
          afterDelete={list}
          onCancel={() => setDeleting(null)}
          onConfirm={() => confirmDelete(deleting)}
        />
      )}
    </Panel>
  );
}
