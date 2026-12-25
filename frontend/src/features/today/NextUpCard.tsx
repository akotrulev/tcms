import type { UseQueryResult } from '@tanstack/react-query';
import { Link as RouterLink } from 'react-router-dom';
import type { Today, TodayItem } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { Button } from '../../components/ui';
import { formatAge } from '../../lib/format';
import { HomeSkeleton } from '../dashboard/HomeRegion';
import { ItemAction } from './ItemAction';
import {
  itemKey,
  releaseLine,
  storyHref,
  testingSummary,
  todayHref,
  todaySentence,
  whyNext,
} from './todayLinks';

export function NextUpCard({
  query,
  showProject,
}: {
  query: UseQueryResult<Today>;
  showProject: boolean;
}) {
  return (
    <section
      aria-label="Next up"
      data-testid="Today.NextUp"
      className="rounded-2xl border border-line bg-panel px-5 py-1 shadow-sm sm:px-6"
    >
      <DataRegion
        testId="Today.NextUp.Content"
        state={{ ...query, refetch: () => void query.refetch() }}
        isEmpty={(data) => !data.nextUp}
        empty={{
          kind: 'by-design',
          title: 'Nothing is next',
          body: 'When something waits on you or is open to anyone, it is named here.',
        }}
        skeleton={<HomeSkeleton />}
      >
        {({ nextUp }) =>
          nextUp && <NextUp key={itemKey(nextUp)} item={nextUp} showProject={showProject} />
        }
      </DataRegion>
    </section>
  );
}

function NextUp({ item, showProject }: { item: TodayItem; showProject: boolean }) {
  const sentence = todaySentence(item);
  const summary = testingSummary(item);
  const story = storyHref(item);
  const context = [showProject && item.projectKey, releaseLine(item), formatAge(item.since)]
    .filter(Boolean)
    .join(' · ');

  return (
    <div className="flex flex-col gap-2.5 py-4">
      <p className="m-0 text-[11px] font-medium tracking-[.06em] text-ink-2 uppercase">
        {`Next up · ${sentence}`}
      </p>
      <h2 className="m-0 text-[20px] leading-snug font-semibold text-ink">
        {item.issueKey !== null && (
          <>
            <Identifier variant="muted" className="mr-2 text-[14px]">
              {item.issueKey}
            </Identifier>{' '}
          </>
        )}
        {item.title}
      </h2>
      {summary && <p className="m-0 text-[14px] text-ink-2">{summary}</p>}
      <p className="m-0 text-[13px] text-ink-2">{whyNext(item)}</p>
      <p className="m-0 text-[12px] text-ink-3">{context}</p>
      <div className="mt-1 flex flex-wrap items-center gap-2">
        <ItemAction item={item} testId="Today.NextUp.Action" prominent />
        {story !== null && story !== actionAddress(item) && (
          <Button asChild>
            <RouterLink to={story} className="no-underline" data-testid="Today.NextUp.Open">
              Open
            </RouterLink>
          </Button>
        )}
      </div>
    </div>
  );
}

/** Starting a run goes to no address of its own, so the story is always a second place to go. */
const actionAddress = (item: TodayItem) => (item.kind === 'CASES_TO_RUN' ? null : todayHref(item));
