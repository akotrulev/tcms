/**
 * Plan 051, S4: the drawer's Details tab, read only. Editing is the issue page's, one press away.
 */
import { useIssue } from '../../api/queries';
import { DataRegion } from '../../components/DataRegion';
import { FileList } from '../../components/FileList';
import { MarkdownText } from '../../components/MarkdownText';
import { AcceptanceCriteria } from '../tracker/AcceptanceCriteria';
import { PullRequestsPanel } from '../tracker/PullRequestsPanel';

export function StoryDetails({ issueKey }: { issueKey: string }) {
  const issue = useIssue(issueKey);

  return (
    <DataRegion
      testId="StoryDrawer.Details"
      state={{ ...issue, refetch: () => void issue.refetch() }}
    >
      {(data) => {
        const files = data.attachments.filter((file) => file.commentId === null);
        const criteria = data.acceptanceCriteria ?? [];
        return (
          <div className="flex flex-col gap-4">
            <section aria-label="Description">
              <h3 className="m-0 mb-1.5 text-[12px] font-semibold text-ink">Description</h3>
              {data.description ? (
                <MarkdownText text={data.description} attachments={files} />
              ) : (
                <p className="m-0 text-[12.5px] text-ink-2">No description yet.</p>
              )}
              <FileList
                attachments={files}
                text={data.description ?? ''}
                testId="StoryDrawer.Files"
              />
            </section>
            {criteria.length > 0 ? (
              <AcceptanceCriteria criteria={criteria} testId="StoryDrawer.Criteria" />
            ) : (
              <p className="m-0 text-[12.5px] text-ink-2">No acceptance criteria.</p>
            )}
            <PullRequestsPanel issue={data} />
          </div>
        );
      }}
    </DataRegion>
  );
}
