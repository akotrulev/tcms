import { Link as RouterLink } from 'react-router-dom';
import type { ReleaseContents, ReleaseIssue } from '../../api/types';
import { Badge } from '../../components/kit';
import { Checkbox } from '../../components/ui/checkbox';
import { plural } from '../../lib/format';
import { SuggestedMark } from '../tracker/SuggestedMark';
import { areaTotals, byAudienceAndArea, partsAtLeast } from './releaseGroups';

const TEST_ID = 'CutRelease';

/**
 * What the cut page lists: the issues by audience and area, each with its **Hold back**. `shown` may
 * be narrowed by a filter; the "will split" note counts what goes to testing, filtered or not.
 */
export function CutIssueList({
  contents,
  shown,
  held,
  onToggle,
}: {
  contents: ReleaseContents;
  shown: readonly ReleaseIssue[];
  held: ReadonlySet<string>;
  onToggle: (key: string) => void;
}) {
  const going = contents.issues.filter((issue) => !held.has(issue.key));
  const totals = areaTotals(byAudienceAndArea(contents, going));

  return (
    <div className="flex flex-col gap-4" data-testid={`${TEST_ID}.IssueList`}>
      {byAudienceAndArea(contents, shown).map((audience) => (
        <section
          key={audience.audienceId ?? 'none'}
          aria-label={`${audience.name}, ${plural(audience.count, 'issue')}`}
          className="overflow-hidden rounded-xl border border-line bg-panel"
        >
          <h2 className="m-0 border-b border-line bg-field/60 px-3.5 py-2 text-[13px] font-semibold text-ink">
            {`${audience.name} · ${audience.count}`}
          </h2>
          {audience.areas.map((area) => {
            const parts = partsAtLeast(totals.get(area.areaId) ?? 0, contents.areaLimit);
            return (
              <div key={area.areaId ?? 'none'} className="border-b border-line last:border-b-0">
                <div className="flex flex-wrap items-baseline gap-2 px-3.5 pt-2 pb-1">
                  <h3 className="m-0 text-[12.5px] font-semibold text-ink-2">
                    {`${area.name} · ${area.issues.length}`}
                  </h3>
                  {parts !== null && (
                    <span className="text-[11.5px] text-ink-4">
                      {`${area.name} will split into at least ${parts} parts`}
                    </span>
                  )}
                </div>
                <ul className="m-0 list-none p-0">
                  {area.issues.map((issue) => (
                    <CutIssueRow
                      key={issue.key}
                      issue={issue}
                      held={held.has(issue.key)}
                      onToggle={onToggle}
                    />
                  ))}
                </ul>
              </div>
            );
          })}
        </section>
      ))}
    </div>
  );
}

/**
 * The key and the Hold back control share one line of their own: a story's tasks name other keys, so
 * they sit below it.
 */
function CutIssueRow({
  issue,
  held,
  onToggle,
}: {
  issue: ReleaseIssue;
  held: boolean;
  onToggle: (key: string) => void;
}) {
  return (
    <li className="border-t border-line px-3.5 py-2 first:border-t-0">
      <div className="flex flex-wrap items-center gap-2">
        <label className="flex cursor-pointer items-center gap-1.5 text-[11.5px] text-ink-3">
          <Checkbox
            checked={held}
            onCheckedChange={() => onToggle(issue.key)}
            aria-label={`Hold back ${issue.key}`}
            data-testid={`${TEST_ID}.HoldBackCheckbox`}
          />
          Hold back
        </label>
        <RouterLink
          to={`/issues/${encodeURIComponent(issue.key)}`}
          data-testid={`${TEST_ID}.IssueLink`}
          className="font-mono text-[12px] text-steel no-underline hover:underline"
        >
          {issue.key}
        </RouterLink>
        <span className="min-w-0 text-[13px] text-ink">{issue.title}</span>
        {issue.suggested.length > 0 && <SuggestedMark />}
        {issue.proposedArea !== null && (
          <Badge tone="plain">{`Proposed area: ${issue.proposedArea}`}</Badge>
        )}
        {issue.sortingPending && <Badge tone="plain">Waiting to be sorted</Badge>}
      </div>
      {issue.summary !== null && <p className="m-0 mt-1 text-[12px] text-ink-3">{issue.summary}</p>}
      {issue.tasks.length > 0 && (
        <p className="m-0 mt-1 text-[11.5px] text-ink-4">
          {`With ${plural(issue.tasks.length, 'task')}: ${issue.tasks.map((task) => task.key).join(', ')}`}
        </p>
      )}
    </li>
  );
}
