import type { UseQueryResult } from '@tanstack/react-query';
import type { NeedsYouOwner, Today, TodayItem } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { Identifier } from '../../components/Identifier';
import { formatAge, formatCount } from '../../lib/format';
import { HomeSkeleton } from '../dashboard/HomeRegion';
import { ItemAction } from './ItemAction';
import { releaseLine, testingSummary, todaySentence, withKeys } from './todayLinks';

const LISTS = {
  YOU: {
    testId: 'Today.Yours',
    title: 'Waiting on you',
    empty: 'Nothing waits on you',
    emptyAfterNext: 'Nothing else waits on you',
  },
  ANYONE: {
    testId: 'Today.Open',
    title: 'Open to anyone',
    empty: 'Nothing is open to anyone',
    emptyAfterNext: 'Nothing else is open to anyone',
  },
} satisfies Record<NeedsYouOwner, Record<string, string>>;

/** The served list of one owner. Its total counts the next-up item, which the card draws instead. */
function listOf(data: Today, owner: NeedsYouOwner) {
  const items = owner === 'YOU' ? data.yours : data.open;
  const total = owner === 'YOU' ? data.yoursTotal : data.openTotal;
  return { items, total: total - (data.nextUp?.owner === owner ? 1 : 0) };
}

export function TodayList({
  owner,
  query,
  showProject,
}: {
  owner: NeedsYouOwner;
  query: UseQueryResult<Today>;
  showProject: boolean;
}) {
  const { testId, title, empty, emptyAfterNext } = LISTS[owner];

  return (
    <section data-testid={testId} aria-label={title}>
      <h2 className="m-0 mb-2 flex items-center gap-2 text-[14px] font-semibold text-ink">
        {title}
        {query.data && (
          <span className="identifier rounded-full bg-wash-3 px-2 py-0.5 text-[11px] font-medium text-ink-2">
            {formatCount(listOf(query.data, owner).total)}
          </span>
        )}
      </h2>
      <div className="overflow-hidden rounded-xl border border-line bg-panel px-3.5">
        <DataRegion
          testId={`${testId}.Content`}
          state={{ ...query, refetch: () => void query.refetch() }}
          isEmpty={(data) => listOf(data, owner).items.length === 0}
          empty={{
            kind: 'by-design',
            title: query.data?.nextUp?.owner === owner ? emptyAfterNext : empty,
          }}
          skeleton={<HomeSkeleton />}
        >
          {(data) => <Rows {...listOf(data, owner)} testId={testId} showProject={showProject} />}
        </DataRegion>
      </div>
    </section>
  );
}

function Rows({
  items,
  total,
  testId,
  showProject,
}: {
  items: TodayItem[];
  total: number;
  testId: string;
  showProject: boolean;
}) {
  return (
    <>
      <ul className="m-0 flex list-none flex-col p-0">
        {withKeys(items).map(({ key, item }) => (
          <Row key={key} item={item} showProject={showProject} />
        ))}
      </ul>
      {total > items.length && (
        <p
          className="m-0 border-t border-line py-2 text-[12px] text-ink-3"
          data-testid={`${testId}.Capped`}
        >
          {`Showing the first ${formatCount(items.length)} of ${formatCount(total)}.`}
        </p>
      )}
    </>
  );
}

function Row({ item, showProject }: { item: TodayItem; showProject: boolean }) {
  const detail = [
    showProject && item.projectKey,
    testingSummary(item),
    releaseLine(item),
    formatAge(item.since),
  ]
    .filter(Boolean)
    .join(' · ');

  return (
    <li
      className="flex flex-wrap items-center gap-x-3 gap-y-2 border-t border-line py-3 first:border-t-0"
      data-testid="Today.Row"
    >
      <div className="min-w-0 flex-[1_1_15rem]">
        <p className="m-0 text-[13px] text-ink">
          <strong className="font-semibold">{todaySentence(item)}</strong>{' '}
          {item.issueKey !== null && (
            <>
              <Identifier variant="muted">{item.issueKey}</Identifier>{' '}
            </>
          )}
          {item.title}
        </p>
        <p className="m-0 text-[12px] text-ink-3">{detail}</p>
      </div>
      <ItemAction item={item} testId="Today.Row.Action" />
    </li>
  );
}
