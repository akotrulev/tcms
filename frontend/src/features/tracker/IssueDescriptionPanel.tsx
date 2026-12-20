/**
 * An issue's description at every level: Markdown with its files, the editor behind **Edit**, and the
 * files the text does not name.
 *
 * Mount it under `key={issue.key}`: what is being typed belongs to one issue.
 */
import { useCallback, useMemo, useRef, useState, type ReactNode } from 'react';
import { useUpdateIssue } from '../../api/queries';
import type { Attachment, Issue } from '../../api/types';
import { FileList } from '../../components/FileList';
import { MarkdownEditor } from '../../components/MarkdownEditor';
import { MarkdownText } from '../../components/MarkdownText';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { RemoveFileButton } from './RemoveFileButton';

export function IssueDescriptionPanel({
  issue,
  testId,
  title = 'Description',
  empty,
}: {
  issue: Issue;
  testId: string;
  title?: string;
  /** What this level says when there is no description. */
  empty: ReactNode;
}) {
  const update = useUpdateIssue(issue.key);
  const [draft, setDraft] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  // True once an edit has closed, so that the Edit button takes the focus back.
  const [closed, setClosed] = useState(false);
  const shown = useRef<HTMLDivElement>(null);
  const { key, projectId } = issue;

  // The description's own files; a comment's belong to the comment.
  const own = useMemo(
    () => issue.attachments.filter((file) => file.commentId === null),
    [issue.attachments],
  );
  const inText = useCallback(
    (file: Attachment) => (
      <RemoveFileButton
        issueKey={key}
        projectId={projectId}
        attachment={file}
        testId="Issue.Description.Remove"
        afterRemove={shown}
      />
    ),
    [key, projectId],
  );
  const inList = useCallback(
    (file: Attachment) => (
      <RemoveFileButton
        issueKey={key}
        projectId={projectId}
        attachment={file}
        testId="Issue.Files.Remove"
        afterRemove={shown}
      />
    ),
    [key, projectId],
  );

  const close = () => {
    setDraft(null);
    setClosed(true);
    update.reset();
  };

  return (
    <Panel
      title={title}
      testId={testId}
      actions={
        draft === null && (
          <PermissionGate projectId={projectId} permission="issue:write">
            {({ allowed }) => (
              <Button
                size="sm"
                autoFocus={closed}
                disabled={!allowed}
                aria-label={`Edit ${title.toLowerCase()}`}
                onClick={() => setDraft(issue.description ?? '')}
                data-testid="Issue.Description.Edit"
              >
                Edit
              </Button>
            )}
          </PermissionGate>
        )
      }
    >
      <div ref={shown} tabIndex={-1} role="group" aria-label={title}>
        {draft !== null ? (
          <form
            className="flex flex-col gap-3"
            onSubmit={(event) => {
              event.preventDefault();
              update.mutate({ description: draft }, { onSuccess: close });
            }}
          >
            <MarkdownEditor
              value={draft}
              onChange={setDraft}
              onBusyChange={setUploading}
              projectId={projectId}
              testId="Issue.Description"
              label={title}
              autoFocus
            />
            {update.isError && (
              <Banner tone="bad" data-testid="Issue.Description.Failed">
                <span role="alert">{describeError(update.error).body}</span>
              </Banner>
            )}
            <div className="flex justify-end gap-2">
              <Button size="sm" variant="quiet" onClick={close} data-testid="Issue.Description.Cancel">
                Cancel
              </Button>
              <Button
                type="submit"
                size="sm"
                variant="primary"
                disabled={uploading || update.isPending}
                data-testid="Issue.Description.Save"
              >
                {update.isPending ? 'Saving…' : 'Save'}
              </Button>
            </div>
          </form>
        ) : issue.description ? (
          <MarkdownText text={issue.description} attachments={own} actions={inText} />
        ) : (
          <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${testId}.Empty`}>
            {empty}
          </p>
        )}
        <FileList
          attachments={own}
          text={issue.description ?? ''}
          actions={inList}
          testId="Issue.Files"
        />
      </div>
    </Panel>
  );
}
