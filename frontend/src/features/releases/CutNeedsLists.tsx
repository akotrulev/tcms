import { Link as RouterLink } from 'react-router-dom';
import { useAnnounce } from '../../a11y/useAnnounce';
import { useAddWaitingIssue } from '../../api/queries';
import { Banner } from '../../components/kit';
import { Button } from '../../components/ui';
import { refusalText } from '../../lib/refusalText';
import { pairId, pairOf, releaseName, type CutNeeds, type UnmetWhy } from './cutNeeds';

const TEST_ID = 'CutRelease';

/**
 * Plan 042, S3: what goes to testing without something it needs, each with what can be done about
 * it, and the needed side's notes, which ask for nothing.
 */
export function CutNeedsLists({
  projectId,
  needs: { unmet, notes },
  chosen,
  disabled,
  onCutAlso,
}: {
  projectId: string;
  needs: CutNeeds;
  /** The releases already in the cut, loaded or not. */
  chosen: ReadonlySet<string>;
  disabled: boolean;
  onCutAlso: (releaseId: string, name: string) => void;
}) {
  const add = useAddWaitingIssue(projectId);
  const announce = useAnnounce();

  const addToRelease = (key: string) =>
    add.mutate(
      { key, stackId: null },
      { onSuccess: () => announce(`${key} added to its release`) },
    );

  return (
    <>
      {unmet.length > 0 && (
        <section
          aria-labelledby="cut-needs-title"
          data-testid={`${TEST_ID}.NeedsList`}
          className="overflow-hidden rounded-xl border border-line bg-panel"
        >
          <h2
            id="cut-needs-title"
            className="m-0 border-b border-line px-3.5 py-2 text-[13px] font-semibold text-ink"
          >
            {`Needs something not in this cut · ${unmet.length}`}
          </h2>
          {add.error && (
            <Banner tone="bad" className="m-2" data-testid={`${TEST_ID}.NeedsError`}>
              <span role="alert">{`${add.variables.key}: ${refusalText(add.error)}`}</span>
            </Banner>
          )}
          <ul className="m-0 list-none p-0">
            {unmet.map(({ need, why }) => (
              <li
                key={pairId(pairOf(need))}
                className="flex flex-wrap items-center gap-2 border-t border-line px-3.5 py-2 first:border-t-0"
              >
                <span className="min-w-0 flex-1 text-[13px] text-ink">
                  <IssueKey issueKey={need.issue.key} /> needs <IssueKey issueKey={need.needs.key} />{' '}
                  <span className="text-ink-3">{need.needs.title}</span>
                </span>
                <span className="text-[12px] text-ink-2">{whyText(why)}</span>
                {why.kind === 'other-release' && !chosen.has(why.releaseId) && (
                  <CutAlsoButton
                    name={why.release}
                    disabled={disabled}
                    onClick={() => onCutAlso(why.releaseId, why.release)}
                  />
                )}
                {why.kind === 'done' && (
                  <Button
                    size="sm"
                    disabled={disabled || add.isPending}
                    aria-label={`Add ${need.needs.key} to release`}
                    onClick={() => addToRelease(need.needs.key)}
                    data-testid={`${TEST_ID}.AddNeededButton`}
                  >
                    Add to release
                  </Button>
                )}
              </li>
            ))}
          </ul>
        </section>
      )}

      {notes.length > 0 && (
        <section
          aria-labelledby="cut-need-notes-title"
          data-testid={`${TEST_ID}.NeedNotesList`}
          className="overflow-hidden rounded-xl border border-line bg-panel"
        >
          <h2
            id="cut-need-notes-title"
            className="m-0 border-b border-line px-3.5 py-2 text-[13px] font-semibold text-ink"
          >
            {`Waiting on this cut in another release · ${notes.length}`}
          </h2>
          <ul className="m-0 list-none p-0">
            {notes.map((need) => {
              const { releaseId } = need.issue;
              const release = releaseName(need.issue);
              return (
                <li
                  key={pairId(pairOf(need))}
                  className="flex flex-wrap items-center gap-2 border-t border-line px-3.5 py-2 first:border-t-0"
                >
                  <span className="min-w-0 flex-1 text-[13px] text-ink">
                    <IssueKey issueKey={need.issue.key} /> needs{' '}
                    <IssueKey issueKey={need.needs.key} /> and is in {release}
                  </span>
                  {releaseId !== null && !chosen.has(releaseId) && (
                    <CutAlsoButton
                      name={release}
                      disabled={disabled}
                      onClick={() => onCutAlso(releaseId, release)}
                    />
                  )}
                </li>
              );
            })}
          </ul>
        </section>
      )}
    </>
  );
}

function whyText(why: UnmetWhy): string {
  switch (why.kind) {
    case 'failed':
      return `failed testing in ${why.release}`;
    case 'other-release':
      return `in ${why.release}, not in this cut`;
    case 'held-back':
      return 'held back: untick its Hold back to send it';
    case 'done':
      return 'done, not in a release';
    case 'not-merged':
      return 'not merged yet';
    case 'no-stack':
      return 'has no stack';
  }
}

function IssueKey({ issueKey }: { issueKey: string }) {
  return (
    <RouterLink
      to={`/issues/${encodeURIComponent(issueKey)}`}
      data-testid={`${TEST_ID}.NeedIssueLink`}
      className="font-mono text-[12px] text-steel no-underline hover:underline"
    >
      {issueKey}
    </RouterLink>
  );
}

function CutAlsoButton({
  name,
  disabled,
  onClick,
}: {
  name: string;
  disabled: boolean;
  onClick: () => void;
}) {
  return (
    <Button
      size="sm"
      disabled={disabled}
      onClick={onClick}
      data-testid={`${TEST_ID}.CutAlsoButton`}
    >
      {`Cut ${name} too`}
    </Button>
  );
}
