/**
 * Plan 051, S4: the drawer's Activity tab, the issue's comments with the box to add one.
 */
import { useIssue } from '../../api/queries';
import { CommentFeed } from '../tracker/CommentFeed';

export function StoryActivity({ issueKey, projectId }: { issueKey: string; projectId: string }) {
  const issue = useIssue(issueKey);
  /* A comment a finding wrote names the finding's files, which the issue lists and the comment does not. */
  const findingFiles =
    (issue.data?.loggedFrom?.length ?? 0) > 0
      ? issue.data?.attachments.filter((file) => file.commentId === null)
      : undefined;

  return (
    <CommentFeed
      key={issueKey}
      issueKey={issueKey}
      projectId={projectId}
      testId="StoryDrawer.Comments"
      findingFiles={findingFiles}
    />
  );
}
