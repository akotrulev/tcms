import { useState } from 'react';
import { ApiError } from '../../api/client';
import { useUnblockIssue } from '../../api/queries';
import type { Issue } from '../../api/types';
import { useAnnounce } from '../../a11y/useAnnounce';
import { Banner } from '../../components/kit';
import { PermissionGate } from '../../components/PermissionGate';
import { Button } from '../../components/ui';
import { describeError } from '../../lib/describeError';
import { formatDateTime } from '../../lib/format';

/**
 * The Blocked banner on an issue (037, S5): the reason, who marked it and when, and **Unblock**.
 *
 * Absent when the issue carries no mark. The word *Blocked* is in the text, so the state is never
 * colour alone. **Unblock** clears the mark and nothing else: the issue stays in its status, and a
 * refusal (a lost permission, a stale tab) is said in place beside the button.
 */
export function BlockedBanner({ issue, testId = 'Issue.Blocked' }: { issue: Issue; testId?: string }) {
  const unblock = useUnblockIssue();
  const announce = useAnnounce();
  const [refused, setRefused] = useState<string | null>(null);

  if (issue.blocked === null) return null;
  const { reason, since, by } = issue.blocked;

  const clear = async () => {
    setRefused(null);
    try {
      await unblock.mutateAsync(issue.key);
      announce(`${issue.key} unblocked`);
    } catch (error) {
      const sentence = error instanceof ApiError ? error.detail : describeError(error).body;
      setRefused(sentence);
      announce(`${issue.key} was not unblocked. ${sentence}`);
    }
  };

  return (
    <Banner tone="warn" data-testid={testId} className="mb-4 items-center">
      <span className="flex-1">
        <strong>Blocked</strong>
        {': '}
        <span data-testid={`${testId}.Reason`}>{reason}</span>
        <span data-testid={`${testId}.Meta`} className="ml-2 text-ink-3">
          {`${by ? `by ${by.displayName} · ` : ''}${formatDateTime(since)}`}
        </span>
        {refused && (
          <span role="alert" data-testid={`${testId}.Refused`} className="mt-1 block">
            {refused}
          </span>
        )}
      </span>
      <PermissionGate projectId={issue.projectId} permission="issue:write">
        {({ allowed }) => (
          <Button
            size="sm"
            disabled={!allowed || unblock.isPending}
            onClick={() => void clear()}
            data-testid={`${testId}.Unblock`}
          >
            Unblock
          </Button>
        )}
      </PermissionGate>
    </Banner>
  );
}
