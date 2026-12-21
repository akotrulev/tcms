import type { Issue, IssuePullRequest } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { Panel } from '../../components/PageHeader';
import { Badge, Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { mergeWaitingBannerLabels, pullRequestStateLabels, pullRequestStateTones } from '../../lib/labels';
import { copyStatusText, useClipboardCopy } from '../../lib/useClipboardCopy';

const TEST_ID = 'IssueDetail';

/**
 * A pull request's address leaves this product, so it is an `<a rel="noreferrer">`, and only when
 * it is an `http(s)` address: the value came from GitHub or, for `prUrl`, from whoever ran an
 * assistant, and a `javascript:` address must never become a link.
 */
function isWebAddress(address: string): boolean {
  try {
    const { protocol } = new URL(address);
    return protocol === 'https:' || protocol === 'http:';
  } catch {
    return false;
  }
}

function ExternalLink({
  href,
  children,
  testId,
}: {
  href: string;
  children: string;
  testId?: string;
}) {
  if (!isWebAddress(href)) return <span data-testid={testId}>{children}</span>;
  return (
    <a
      href={href}
      target="_blank"
      rel="noreferrer"
      data-testid={testId}
      className="min-w-0 break-words text-steel no-underline hover:underline"
    >
      {children}
    </a>
  );
}

/** The branch an issue's pull request should start from, with the one-press copy of it. */
function BranchName({ branchName }: { branchName: string }) {
  const { outcome, copy } = useClipboardCopy(branchName);
  return (
    <div className="flex flex-col gap-1">
      <span className="font-mono text-[11px] tracking-[.06em] text-ink-4 uppercase">Branch</span>
      <div className="flex flex-wrap items-center gap-2">
        <Identifier variant="muted" className="break-all whitespace-normal" testId={`${TEST_ID}.BranchName`}>
          {branchName}
        </Identifier>
        <Button size="sm" onClick={copy} data-testid={`${TEST_ID}.BranchName.Copy`}>
          Copy branch name
        </Button>
      </div>
      <span role="status" className="text-[12px] text-ink-2" data-testid={`${TEST_ID}.BranchName.Status`}>
        {copyStatusText(outcome)}
      </span>
      <p className="m-0 text-[11.5px] leading-[1.55] text-ink-4">
        Start the branch with this name and the pull request follows the card.
      </p>
    </div>
  );
}

function PullRequestRow({ pullRequest }: { pullRequest: IssuePullRequest }) {
  const mergedElsewhere = pullRequest.state === 'MERGED' && !pullRequest.intoDefaultBranch;
  return (
    <li
      data-testid={`${TEST_ID}.PullRequests.Row`}
      className="flex flex-col gap-1 border-t border-line py-2 first:border-t-0 first:pt-0"
    >
      <span className="flex flex-wrap items-center gap-2 text-[13px]">
        <Identifier variant="muted">{`${pullRequest.repository} #${pullRequest.number}`}</Identifier>
        <Badge tone={pullRequestStateTones[pullRequest.state]} data-testid={`${TEST_ID}.PullRequests.State`}>
          {pullRequestStateLabels[pullRequest.state]}
        </Badge>
        {!pullRequest.delivers && (
          <Badge tone="plain" data-testid={`${TEST_ID}.PullRequests.Mentions`}>
            mentions
          </Badge>
        )}
        {pullRequest.fromFork && <Badge tone="plain">fork</Badge>}
      </span>
      <ExternalLink href={pullRequest.url} testId={`${TEST_ID}.PullRequests.Title`}>
        {pullRequest.title}
      </ExternalLink>
      <span className="text-[11.5px] text-ink-3">
        {`by ${pullRequest.authorLogin}`}
        {mergedElsewhere && (
          <span data-testid={`${TEST_ID}.PullRequests.Into`}>{` · into ${pullRequest.baseBranch}`}</span>
        )}
      </span>
    </li>
  );
}

/**
 * The issue's branch name and the pull requests GitHub has reported for it (plan 038 S2).
 *
 * `prUrl`, the link an assistant or a person reports by hand, stays and shows as a row of its own
 * when no pull request here has that address. Titles and logins are other people's text: rendered
 * as text, never as markup.
 */
export function PullRequestsPanel({ issue }: { issue: Issue }) {
  const reported =
    issue.prUrl && !issue.pullRequests.some((pullRequest) => pullRequest.url === issue.prUrl) ?
      issue.prUrl
    : null;

  return (
    <Panel title="Pull requests" testId={`${TEST_ID}.PullRequests`}>
      <div className="flex flex-col gap-4">
        <BranchName branchName={issue.branchName} />

        {issue.pullRequests.length === 0 && !reported ?
          <p className="m-0 text-[12.5px] text-ink-3" data-testid={`${TEST_ID}.PullRequests.Empty`}>
            No pull request names this issue yet.
          </p>
        : <ul className="m-0 flex list-none flex-col p-0">
            {issue.pullRequests.map((pullRequest) => (
              <PullRequestRow key={pullRequest.url} pullRequest={pullRequest} />
            ))}
            {reported && (
              <li
                data-testid={`${TEST_ID}.PullRequests.Reported`}
                className="flex flex-wrap items-center gap-2 border-t border-line py-2 first:border-t-0 first:pt-0"
              >
                <ExternalLink href={reported}>{reported}</ExternalLink>
                <Badge tone="plain">reported by hand</Badge>
              </li>
            )}
          </ul>
        }
      </div>
    </Panel>
  );
}

/** Why a delivered merge has not completed the issue — in words, with the remedy (plan 038 S2). */
export function MergeWaitingBanner({ issue }: { issue: Issue }) {
  if (!issue.mergeWaiting) return null;
  return (
    <Banner tone="warn" className="mb-4" data-testid={`${TEST_ID}.MergeWaiting`}>
      <span>{mergeWaitingBannerLabels[issue.mergeWaiting]}</span>
    </Banner>
  );
}
