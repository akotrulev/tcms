/**
 * Plan 043, S1 — where a cut release stands: the counts, the areas tested, what blocks the close, the
 * two key lists and each owner's share.
 */
import { Fragment, type ReactNode } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { ReleaseContents } from '../../api/types';
import { Button } from '../../components/ui';
import { formatDateTime, plural } from '../../lib/format';
import { areaTestStateLabels, testStateLabels, verdictResultLabels } from '../../lib/labels';
import { toast } from '../../notifications/toast';
import {
  COUNTED,
  areasTested,
  blockingKeys,
  byOwner,
  countStates,
  keysToCopy,
  leftOf,
  type OwnerSummary,
  type TestCounts,
} from './testingSummary';

const TEST_ID = 'ReleaseContents';

/**
 * "3 passed", "1 ready to re-test": one number beside its words, the empty ones left out unless asked.
 * Each is led by a space, so its number never runs into the one before it when read as text.
 */
export function CountList({ counts, zeros }: { counts: TestCounts; zeros?: boolean }) {
  return COUNTED.filter(({ field }) => zeros || counts[field] > 0).map(({ field, state }) => (
    <Fragment key={field}>
      {' '}
      <span className="whitespace-nowrap">
        {`${counts[field]} ${testStateLabels[state].toLowerCase()}`}
      </span>
    </Fragment>
  ));
}

export function TestingSummary({
  contents,
  chosenOwner,
  onChooseOwner,
  steps,
}: {
  contents: ReleaseContents;
  /** The release's step buttons and what they open. */
  steps?: ReactNode;
  /** The owner filter's person, or null for the areas nobody owns; undefined when it names neither. */
  chosenOwner: string | null | undefined;
  onChooseOwner: (ownerId: string | null) => void;
}) {
  const areas = areasTested(contents);
  const blocking = blockingKeys(contents.issues);
  const { smokeTest } = contents;

  return (
    <div className="flex flex-col gap-3">
      <section
        aria-label="Testing"
        className="flex flex-col gap-1.5 rounded-xl border border-line bg-panel px-3.5 py-2.5 text-[12.5px] text-ink-2"
      >
        <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5">
          <div
            className="flex flex-wrap items-center gap-x-3 gap-y-1"
            data-testid={`${TEST_ID}.Counts`}
          >
            <CountList counts={countStates(contents.issues)} zeros />
            <span className="text-ink-3">{`Areas tested: ${areas.tested} of ${areas.total}`}</span>
          </div>
          <div className="ml-auto flex gap-2">
            <Button
              size="sm"
              onClick={() => void copyKeys(keysToCopy(contents, 'passed'))}
              data-testid={`${TEST_ID}.CopyPassedButton`}
            >
              Copy passed
            </Button>
            <Button
              size="sm"
              onClick={() => void copyKeys(keysToCopy(contents, 'failed'))}
              data-testid={`${TEST_ID}.CopyFailedButton`}
            >
              Copy failed
            </Button>
          </div>
        </div>
        {steps}
        {contents.productionAt !== null && (
          <p className="m-0" data-testid={`${TEST_ID}.SmokeTest`}>
            {smokeTest
              ? `Smoke test: ${verdictResultLabels[smokeTest.result]} by ${smokeTest.recordedBy.displayName}, ${formatDateTime(smokeTest.recordedAt)}`
              : 'Smoke test: not recorded'}
          </p>
        )}
        {blocking.length > 0 && (
          <p className="m-0 flex flex-wrap gap-x-2" data-testid={`${TEST_ID}.Blocking`}>
            <span>Must test, not passed:</span>
            {blocking.map((key) => (
              <RouterLink
                key={key}
                to={`/issues/${encodeURIComponent(key)}`}
                data-testid={`${TEST_ID}.BlockingLink`}
                className="font-mono text-[12px] text-steel no-underline hover:underline"
              >
                {key}
              </RouterLink>
            ))}
          </p>
        )}
      </section>
      <ByPerson owners={byOwner(contents)} chosen={chosenOwner} onChoose={onChooseOwner} />
    </div>
  );
}

async function copyKeys(keys: string[]): Promise<void> {
  if (keys.length === 0) {
    toast('No issue to copy');
    return;
  }
  try {
    await navigator.clipboard.writeText(keys.join(', '));
    toast(`Copied ${plural(keys.length, 'key')}`, { variant: 'success' });
  } catch {
    toast('The browser blocked the clipboard', { variant: 'error' });
  }
}

function ByPerson({
  owners,
  chosen,
  onChoose,
}: {
  owners: OwnerSummary[];
  chosen: string | null | undefined;
  onChoose: (ownerId: string | null) => void;
}) {
  if (owners.length === 0) return null;
  return (
    <section
      aria-label="By person"
      className="overflow-hidden rounded-xl border border-line bg-panel"
      data-testid={`${TEST_ID}.ByPerson`}
    >
      <h2 className="m-0 border-b border-line bg-field/60 px-3.5 py-2 text-[13px] font-semibold text-ink">
        By person
      </h2>
      <ul className="m-0 list-none p-0">
        {owners.map((owner) => (
          <li
            key={owner.ownerId ?? 'nobody'}
            className="flex flex-wrap items-center gap-x-3 gap-y-1 border-t border-line px-3.5 py-1.5 text-[12px] text-ink-3 first:border-t-0"
          >
            <button
              type="button"
              aria-pressed={chosen === owner.ownerId}
              onClick={() => onChoose(owner.ownerId)}
              data-testid={`${TEST_ID}.ByPersonButton`}
              className="min-h-6 cursor-pointer border-0 bg-transparent p-0 text-[12.5px] font-semibold text-steel underline-offset-4 hover:underline aria-pressed:underline"
            >
              {owner.name}
            </button>
            <span>
              {owner.areas
                .map((area) => `${area.name}: ${areaTestStateLabels[area.testState]}`)
                .join(' · ')}
            </span>
            <span className="ml-auto flex gap-3 text-ink-2">
              <span>{`${owner.counts.passed} passed`}</span>
              <span>{`${owner.counts.failed} failed`}</span>
              <span>{`${leftOf(owner.counts)} left`}</span>
            </span>
          </li>
        ))}
      </ul>
    </section>
  );
}
