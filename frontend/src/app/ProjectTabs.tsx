import { ChevronDown } from 'lucide-react';
import { Link as RouterLink, NavLink } from 'react-router-dom';
import { useToday } from '../api/queries';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from '../components/ui';
import { cn } from '../lib/cn';
import type { NavItem } from './nav';
import { navTestId, useProjectNav } from './shellNav';

const tabClass = (active: boolean) =>
  cn(
    'flex h-8 items-center rounded-md px-2.5 text-[13px] font-medium whitespace-nowrap no-underline max-md:px-1.5',
    'focus-visible:outline-2 focus-visible:outline-offset-1 focus-visible:outline-[color:var(--color-given)]',
    active ? 'bg-steel/12 font-semibold text-ink' : 'text-ink-3 hover:bg-wash-1 hover:text-ink-2',
  );

/**
 * The project's tabs and More (023 §3, 051): the primary tabs, a divider, the other tabs and More.
 * The primary tabs never fold; the other tabs fold into More below `lg`, so More lists them there
 * (as `lg:hidden` items) before the `more` entries. More is labelled with the active entry when one
 * of the `more` entries is the current place, and is then drawn active; when a folded tab is current,
 * More takes its name only below `lg`, so the current place is never nowhere. Below `sm` the whole row
 * gives way to the bottom bar (`BottomTabs`).
 */
export function ProjectTabs({ projectId }: { projectId: string }) {
  const { primary, folded, overflow, isCurrent, activeInMore, activeFolded, listed } =
    useProjectNav(projectId);

  return (
    <>
      <nav
        aria-label="Project"
        data-testid="Nav.ProjectTabs"
        className="flex items-center gap-0.5 max-sm:hidden"
      >
        {primary.map((tab) => (
          <NavLink
            key={tab.label}
            to={tab.to(projectId)}
            end={tab.end}
            data-testid={navTestId(tab.label)}
            className={({ isActive }) => tabClass(isActive)}
          >
            {tab.label}
            {tab.countsWaiting && listed && (
              <WaitingCount projectId={projectId} testId="Nav.TodayCount" className="ml-1.5" />
            )}
          </NavLink>
        ))}
        {folded.length > 0 && (
          <span aria-hidden className="mx-1 h-5 w-px shrink-0 bg-line max-lg:hidden" />
        )}
        {folded.map((tab) => (
          <NavLink
            key={tab.label}
            to={tab.to(projectId)}
            end={tab.end}
            data-testid={navTestId(tab.label)}
            className={({ isActive }) => cn(tabClass(isActive), 'max-lg:hidden')}
          >
            {tab.label}
          </NavLink>
        ))}
      </nav>
      {overflow.length > 0 && (
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <button
              type="button"
              data-testid="Nav.More"
              aria-label={activeInMore ? `More: ${activeInMore.label}` : 'More'}
              className={cn(
                tabClass(Boolean(activeInMore)),
                'cursor-pointer gap-1 border-0 bg-transparent max-sm:hidden',
                activeFolded && 'max-lg:bg-steel/12 max-lg:font-semibold max-lg:text-ink',
              )}
            >
              {activeInMore ? (
                activeInMore.label
              ) : activeFolded ? (
                <>
                  <span className="max-lg:hidden">More</span>
                  <span className="lg:hidden">{activeFolded.label}</span>
                </>
              ) : (
                'More'
              )}
              <ChevronDown aria-hidden className="size-3.5 shrink-0" />
            </button>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="start" className="min-w-[200px]">
            <MoreItems projectId={projectId} items={overflow} isCurrent={isCurrent} />
          </DropdownMenuContent>
        </DropdownMenu>
      )}
    </>
  );
}

/** What More holds, the same from the top bar and the bottom bar. */
export function MoreItems({
  projectId,
  items,
  isCurrent,
}: {
  projectId: string;
  items: NavItem[];
  isCurrent: (item: NavItem) => boolean;
}) {
  return items.map((item) => {
    const Icon = item.icon;
    const current = isCurrent(item);
    return (
      <DropdownMenuItem
        key={item.label}
        asChild
        className={cn(item.placement === 'tab' && 'lg:hidden')}
      >
        <RouterLink
          to={item.to(projectId)}
          data-testid={navTestId(item.label)}
          aria-current={current ? 'page' : undefined}
        >
          <Icon aria-hidden className="size-4 text-ink-3" />
          <span className={cn(current && 'font-semibold text-ink')}>{item.label}</span>
        </RouterLink>
      </DropdownMenuItem>
    );
  });
}

/**
 * What waits on the reader in the project, from the same read as the Today page. Nothing is drawn
 * while the read is loading or failed, or when nothing waits: the tab never waits for its number.
 */
export function WaitingCount({
  projectId,
  testId,
  className,
}: {
  projectId: string;
  testId: string;
  className?: string;
}) {
  const today = useToday(projectId);
  const waiting = today.isError ? 0 : (today.data?.yoursTotal ?? 0);
  if (waiting === 0) return null;

  return (
    <>
      {' '}
      <span
        data-testid={testId}
        className={cn(
          'rounded-full bg-wash-3 px-1.5 py-0.5 font-mono text-[11px] leading-none font-medium text-ink-2',
          className,
        )}
      >
        {waiting}
      </span>
      <span className="sr-only"> waiting on you</span>
    </>
  );
}
