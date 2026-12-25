import { Link as RouterLink } from 'react-router-dom';

import { EPIC_COMPLETION_LIMIT, useEpicCompletions, useIssues } from '../../api/queries';
import type { IssueCompletion } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Panel } from '../../components/PageHeader';
import { PermissionGate } from '../../components/PermissionGate';
import { Button } from '../../components/ui';
import { CompletionMeter } from '../tracker/CompletionMeter';
import { StatusBadge } from '../tracker/StatusBadge';
import { TypeIcon } from '../tracker/TypeIcon';

/* The ids keep the name of the Overview this panel came from (plan 051, AC25). */
const TEST_ID = 'ProjectOverview';

/**
 * The epics, each with its completion meter and its basis.
 *
 * **The completion is a second read per epic**, because `IssueSummary` does not carry one:
 * completion is epics-only and computed server-side (D8), so the only honest way to a meter is
 * `GET /issues/{key}` per epic. {@link useEpicCompletions} does that as one combined region state
 * and caps the count — see {@link EPIC_COMPLETION_LIMIT} and this panel's footer, which says when
 * the cap was reached rather than silently drawing fewer meters than there are epics.
 *
 * A meter is rendered only where a completion actually arrived. An epic whose read came back with
 * `completion: null` gets the row and no meter: that field is nullable on the wire, and a meter
 * reading 0% where the server sent nothing is a percentage of nothing.
 */
export function EpicsPanel({ projectId }: { projectId: string }) {
  const epics = useIssues(projectId, { level: 'EPIC' }, 'key');
  const rows = epics.data ?? [];
  const completions = useEpicCompletions(rows.map((epic) => epic.key));
  const capped = rows.length > EPIC_COMPLETION_LIMIT;

  return (
    <Panel
      flush
      title="Epics"
      count={rows.length}
      testId={`${TEST_ID}.Epics`}
      actions={
        <PermissionGate projectId={projectId} permission="issue:write">
          {({ allowed }) =>
            allowed ? (
              <Button asChild size="sm" data-testid={`${TEST_ID}.Epics.New`}>
                <RouterLink to={`/projects/${projectId}/work/new`}>+ New epic</RouterLink>
              </Button>
            ) : (
              // Disabled rather than hidden (§31): a reader learns the capability exists.
              <Button size="sm" disabled data-testid={`${TEST_ID}.Epics.New`}>
                + New epic
              </Button>
            )
          }
        </PermissionGate>
      }
    >
      <DataRegion
        testId={`${TEST_ID}.Epics.Region`}
        state={{ ...epics, refetch: () => void epics.refetch() }}
        isEmpty={(data) => data.length === 0}
        empty={{
          kind: 'no-records',
          title: 'No epics yet',
          body: 'An epic is a body of work with a goal — it holds stories, and its completion is computed from them. A project can run perfectly well without one.',
        }}
      >
        {(data) => (
          <div className="flex flex-col gap-3 p-3.5">
            {data.map((epic) => (
              <RouterLink
                key={epic.key}
                to={`/issues/${encodeURIComponent(epic.key)}`}
                data-testid={`${TEST_ID}.Epics.Row`}
                className="block rounded-lg border border-line bg-paper px-2.5 py-2.5 no-underline hover:border-line-strong"
              >
                <div className="flex flex-wrap items-center gap-2">
                  <TypeIcon type={epic.type} />
                  <strong className="text-[13px] text-ink">{epic.title}</strong>
                  <Identifier variant="muted">{epic.key}</Identifier>
                  <StatusBadge status={epic.status} />
                </div>

                <div className="mt-2">
                  <EpicCompletion
                    completion={completions.data?.[epic.key] ?? null}
                    pending={completions.isPending}
                    failed={completions.isError}
                  />
                </div>
              </RouterLink>
            ))}
          </div>
        )}
      </DataRegion>

      {capped && (
        <div className="border-t border-line px-3.5 py-2.5">
          <span className="text-[11.5px] text-ink-4" data-testid={`${TEST_ID}.Epics.Capped`}>
            {`Completion is shown for the first ${EPIC_COMPLETION_LIMIT} epics — each one is a read of its own, and a project with ${rows.length} of them is not asking what each one's percentage is.`}
          </span>
        </div>
      )}
    </Panel>
  );
}

/**
 * One epic's meter, or the honest absence of one.
 *
 * Three states and they are genuinely three: the reads are in flight, they failed, or they arrived
 * and this epic has no completion. Collapsing the last two would say "no percentage" about an epic
 * whose percentage merely could not be fetched.
 */
function EpicCompletion({
  completion,
  pending,
  failed,
}: {
  completion: IssueCompletion | null;
  pending: boolean;
  failed: boolean;
}) {
  if (pending) {
    return (
      <span className="text-[11.5px] text-ink-4" data-testid={`${TEST_ID}.Epics.Row.Loading`}>
        Counting…
      </span>
    );
  }
  if (failed) {
    return (
      <span className="text-[11.5px] text-ink-4" data-testid={`${TEST_ID}.Epics.Row.Failed`}>
        Completion could not be read — open the epic for its own figure.
      </span>
    );
  }
  if (completion === null) {
    return (
      <span className="text-[11.5px] text-ink-4" data-testid={`${TEST_ID}.Epics.Row.NoCompletion`}>
        No completion for this epic.
      </span>
    );
  }
  return <CompletionMeter completion={completion} testId={`${TEST_ID}.Epics.Row.Completion`} />;
}
