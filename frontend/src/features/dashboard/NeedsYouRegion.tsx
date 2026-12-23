import { ChevronDown, ChevronRight } from 'lucide-react';
import { useState } from 'react';
import { Link as RouterLink } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import type { NeedsYou, NeedsYouItem, NeedsYouOwner } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { formatAge, formatCount, formatDateTime, plural } from '../../lib/format';
import { needsYouLabels, needsYouWaitingLabels } from '../../lib/labels';
import { HomeRegion } from './HomeRegion';
import { needsYouHref } from './homeLinks';

/** More items than this of one kind in one project are drawn as one row that opens. */
const FOLD_OVER = 3;

const GROUPS: { owner: NeedsYouOwner; label: string }[] = [
  { owner: 'YOU', label: 'Yours' },
  { owner: 'ANYONE', label: 'Open to anyone' },
];

const ROW =
  'flex w-full flex-wrap items-baseline gap-x-3 gap-y-0.5 rounded-md px-2 py-1.5 text-left text-[12.5px] ' +
  'text-ink no-underline hover:bg-wash-3 focus-visible:outline-2 focus-visible:outline-offset-[-2px] ' +
  'focus-visible:outline-[color:var(--color-given)]';

export function NeedsYouRegion({
  query,
  noProject,
}: {
  query: UseQueryResult<NeedsYou>;
  noProject: boolean;
}) {
  return (
    <HomeRegion
      testId="Home.NeedsYou"
      title="Needs you"
      query={query}
      noProject={noProject}
      isEmpty={(data) => data.items.length === 0}
      emptyTitle="Nothing waits on you"
    >
      {({ items, total }) => (
        <div className="flex flex-col gap-3 py-3">
          {GROUPS.map(({ owner, label }) => (
            <Group key={owner} label={label} items={items.filter((item) => item.owner === owner)} />
          ))}
          {total > items.length && (
            <p className="m-0 text-[12px] text-ink-3" data-testid="Home.NeedsYou.Capped">
              {`Showing the oldest ${formatCount(items.length)} of ${formatCount(total)}. Pick a project to narrow the list.`}
            </p>
          )}
        </div>
      )}
    </HomeRegion>
  );
}

function Group({ label, items }: { label: string; items: NeedsYouItem[] }) {
  return (
    <div>
      <h3 className="m-0 mb-1 text-[12px] font-semibold text-ink-3">{`${label} (${formatCount(items.length)})`}</h3>
      {items.length === 0 ? (
        <p className="m-0 px-2 text-[12px] text-ink-4">Nothing here.</p>
      ) : (
        <ul className="m-0 flex list-none flex-col p-0">
          {foldByKind(items).map((row) => (
            <li key={row.key}>
              {row.items.length === 1 ? <Row item={row.items[0]} /> : <Fold items={row.items} />}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function Row({ item }: { item: NeedsYouItem }) {
  const sentence =
    item.kind === 'AI_WAITING' && item.waitingReason !== null
      ? needsYouWaitingLabels[item.waitingReason]
      : needsYouLabels[item.kind];

  return (
    <RouterLink to={needsYouHref(item)} className={ROW} data-testid="Home.NeedsYouRow">
      <span className="font-medium">
        {sentence}
        {item.count > 1 && ` (${formatCount(item.count)})`}
      </span>{' '}
      <Identifier variant="muted">{item.projectKey}</Identifier>{' '}
      <span className="min-w-0 flex-1 text-ink-2">
        {item.issueKey !== null && (
          <>
            <Identifier>{item.issueKey}</Identifier>{' '}
          </>
        )}
        {item.title}
      </span>{' '}
      <Age since={item.since} />
    </RouterLink>
  );
}

function Fold({ items }: { items: NeedsYouItem[] }) {
  const [open, setOpen] = useState(false);
  const [oldest] = items;
  const Chevron = open ? ChevronDown : ChevronRight;

  return (
    <>
      <button
        type="button"
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className={`${ROW} cursor-pointer border-0 bg-transparent`}
        data-testid="Home.NeedsYouMore"
      >
        <Chevron aria-hidden className="size-3.5 self-center text-ink-3" />
        <span className="font-medium">{needsYouLabels[oldest.kind]}</span>{' '}
        <Identifier variant="muted">{oldest.projectKey}</Identifier>{' '}
        <span className="min-w-0 flex-1 text-ink-2">{plural(items.length, 'item')}</span>{' '}
        <Age since={oldest.since} />
      </button>
      {open && (
        <ul className="m-0 flex list-none flex-col p-0 pl-5">
          {withKeys(items).map(({ key, item }) => (
            <li key={key}>
              <Row item={item} />
            </li>
          ))}
        </ul>
      )}
    </>
  );
}

function Age({ since }: { since: string }) {
  return (
    <span className="text-[11.5px] text-ink-4" title={formatDateTime(since)}>
      {formatAge(since)}
    </span>
  );
}

/** An item carries no id: what it is about names it, and twins are numbered. */
function withKeys(items: NeedsYouItem[]): { key: string; item: NeedsYouItem }[] {
  const seen = new Map<string, number>();

  return items.map((item) => {
    const about = [
      item.kind,
      item.projectId,
      item.issueKey,
      item.releaseId,
      item.runId,
      item.findingId,
      item.reviewId,
      item.waitingReason,
      item.title,
      item.since,
    ].join('|');
    const twin = seen.get(about) ?? 0;
    seen.set(about, twin + 1);
    return { key: `${about}|${twin}`, item };
  });
}

/** In the order served, so a fold stands where its oldest item would. */
function foldByKind(items: NeedsYouItem[]): { key: string; items: NeedsYouItem[] }[] {
  const groupOf = (item: NeedsYouItem) => `${item.projectId}|${item.kind}`;
  const groups = new Map<string, NeedsYouItem[]>();
  for (const item of items) {
    groups.set(groupOf(item), [...(groups.get(groupOf(item)) ?? []), item]);
  }

  return withKeys(items).flatMap(({ key, item }) => {
    const group = groups.get(groupOf(item)) ?? [item];
    if (group.length <= FOLD_OVER) return [{ key, items: [item] }];
    return group[0] === item ? [{ key: groupOf(item), items: group }] : [];
  });
}
