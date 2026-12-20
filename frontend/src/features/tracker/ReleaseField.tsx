import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import {
  useExcludeFromRelease,
  useIncludeInRelease,
  useStacks,
  useUpdateIssue,
} from '../../api/queries';
import type { Issue, IssueReleaseIntent } from '../../api/types';
import { PermissionGate } from '../../components/PermissionGate';
import { Badge, Banner } from '../../components/kit';
import { Field } from '../../components/kit/Field';
import { Button } from '../../components/ui';
import { NativeSelect } from '../../components/ui/native-select';
import { issueReleaseStateLabels, releaseStatusLabels } from '../../lib/labels';
import { refusalText } from '../../lib/refusalText';
import { isFrozen } from './issueFrozen';

/**
 * An issue's Release on its detail page (plan 036).
 *
 * There is no release picker: the release is always its stack's **open** one, so what the field
 * offers is a standing — *Targeting* (planned for it) or *In the release* (the work is in) — and
 * the action that switches between them. Without a stack there is nothing to target; once the
 * release is cut or closed the field is the release's name and nothing else.
 */
export function ReleaseField({ issue }: { issue: Issue }) {
  const stacks = useStacks(issue.projectId);
  const update = useUpdateIssue(issue.key);
  const include = useIncludeInRelease();
  const exclude = useExcludeFromRelease();
  const [refusal, setRefusal] = useState<string | null>(null);

  const stackName = issue.stack?.name ?? '';
  const release = issue.release ?? null;
  const open = stacks.data?.find((stack) => stack.id === issue.stackId)?.openRelease ?? null;
  const pending = update.isPending || include.isPending || exclude.isPending;
  const settle = { onError: (error: unknown) => setRefusal(refusalText(error)) };
  const run = (act: () => void) => {
    setRefusal(null);
    act();
  };

  if (release && isFrozen(issue)) {
    return (
      <Field label="Release" htmlFor="Issue-release">
        <span id="Issue-release" data-testid="Issue.Release.Frozen" className="flex items-center gap-1.5 text-[12.5px]">
          <RouterLink
            to={`/releases/${encodeURIComponent(release.id)}`}
            className="text-steel no-underline hover:underline"
          >
            {`${stackName} ${release.version}`}
          </RouterLink>
          <Badge tone="plain">{releaseStatusLabels[release.status]}</Badge>
        </span>
      </Field>
    );
  }

  return (
    <PermissionGate projectId={issue.projectId} permission="issue:write">
      {({ allowed, reason }) => (
        <Field label="Release" htmlFor="Issue-release" error={refusal ?? undefined}>
          <div id="Issue-release" className="flex flex-col gap-2 text-[12.5px]" data-testid="Issue.Release">
            {issue.stackId === null && (
              <span className="text-ink-3" data-testid="Issue.Release.NeedsStack">
                Choose a stack to plan this into its open release.
              </span>
            )}

            {issue.stackId !== null && release === null && (
              <>
                <span className="text-ink-3" data-testid="Issue.Release.None">
                  Not in a release.
                </span>
                <div>
                  <Button
                    size="sm"
                    disabled={!allowed || pending || open === null}
                    title={allowed ? undefined : reason}
                    data-testid="Issue.Release.Target"
                    onClick={() => run(() => update.mutate({ release: 'TARGET' }, settle))}
                  >
                    {open ? `Target ${stackName} ${open.version}` : 'No open release'}
                  </Button>
                </div>
              </>
            )}

            {release && issue.releaseState && (
              <>
                <span className="flex flex-wrap items-center gap-1.5" data-testid="Issue.Release.State">
                  <Badge tone={issue.releaseState === 'IN' ? 'passed' : 'steel'}>
                    {issueReleaseStateLabels[issue.releaseState]}
                  </Badge>
                  <RouterLink
                    to={`/releases/${encodeURIComponent(release.id)}`}
                    className="text-steel no-underline hover:underline"
                    data-testid="Issue.Release.Link"
                  >
                    {`${stackName} ${release.version}`}
                  </RouterLink>
                </span>
                <div className="flex flex-wrap gap-1.5">
                  {issue.releaseState === 'TARGETING' ?
                    <Button
                      size="sm"
                      variant="primary"
                      disabled={!allowed || pending}
                      title={allowed ? undefined : reason}
                      data-testid="Issue.Release.MoveIn"
                      onClick={() => run(() => include.mutate(issue.key, settle))}
                    >
                      Move in
                    </Button>
                  : <Button
                      size="sm"
                      disabled={!allowed || pending}
                      title={allowed ? undefined : reason}
                      data-testid="Issue.Release.MoveOut"
                      onClick={() => run(() => exclude.mutate(issue.key, settle))}
                    >
                      Move out
                    </Button>
                  }
                  <Button
                    size="sm"
                    variant="quiet"
                    disabled={!allowed || pending}
                    title={allowed ? undefined : reason}
                    data-testid="Issue.Release.Remove"
                    onClick={() => run(() => update.mutate({ release: 'NONE' }, settle))}
                  >
                    Take out of the release
                  </Button>
                </div>
              </>
            )}

            {stacks.isError && (
              <Banner tone="warn" data-testid="Issue.Release.Failed">
                <span>The open release did not load.</span>
              </Banner>
            )}
          </div>
        </Field>
      )}
    </PermissionGate>
  );
}

/**
 * The create form's release choice: none, or target the stack's open release.
 *
 * `IN` is not on offer — an issue is moved in from its detail page once the work is there — and
 * the choice is disabled until a stack is picked, with the reason on the control.
 */
export function ReleaseIntentSelect({
  id,
  value,
  onChange,
  openVersion,
  stackName,
  testId,
}: {
  id: string;
  value: IssueReleaseIntent;
  onChange: (intent: IssueReleaseIntent) => void;
  openVersion: string | null;
  stackName: string;
  testId: string;
}) {
  const noStack = stackName === '';
  return (
    <NativeSelect
      id={id}
      value={noStack ? 'NONE' : value}
      disabled={noStack}
      title={noStack ? 'Choose a stack first.' : undefined}
      data-testid={testId}
      onChange={(event) => onChange(event.target.value === 'TARGET' ? 'TARGET' : 'NONE')}
    >
      <option value="NONE">— none —</option>
      {openVersion !== null && <option value="TARGET">{`Targeting ${stackName} ${openVersion}`}</option>}
    </NativeSelect>
  );
}
