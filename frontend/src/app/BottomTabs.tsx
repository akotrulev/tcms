import { Ellipsis } from 'lucide-react';
import { NavLink } from 'react-router-dom';
import { DropdownMenu, DropdownMenuContent, DropdownMenuTrigger } from '../components/ui';
import { cn } from '../lib/cn';
import { MoreItems, WaitingCount } from './ProjectTabs';
import { useActiveProject, useProjectNav } from './shellNav';

const itemClass = (active: boolean) =>
  cn(
    'relative flex min-h-14 min-w-0 flex-1 flex-col items-center justify-center gap-0.5 rounded-md',
    'text-[11px] no-underline',
    'focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-[color:var(--color-given)]',
    active ? 'bg-steel/12 font-semibold text-ink' : 'font-medium text-ink-3',
  );

/**
 * The project's primary tabs and More, fixed at the bottom below `sm` (051), where the top bar has no
 * room for them. Drawn only when a project is resolved. Its spacer keeps the end of a page scrollable
 * clear of the bar, and `data-bottom-bar` is what anything else fixed to the bottom offsets itself by.
 */
export function BottomTabs() {
  const { activeProjectId } = useActiveProject();
  return activeProjectId ? <Bar projectId={activeProjectId} /> : null;
}

function Bar({ projectId }: { projectId: string }) {
  const { primary, overflow, isCurrent, activeInMore, activeFolded, listed } =
    useProjectNav(projectId);
  const currentInMore = activeInMore ?? activeFolded;

  return (
    <>
      <div aria-hidden className="h-[calc(3.5rem+1px+env(safe-area-inset-bottom))] shrink-0 sm:hidden" />
      <nav
        aria-label="Main"
        data-testid="Nav.BottomTabs"
        data-bottom-bar
        className="fixed inset-x-0 bottom-0 z-20 flex gap-1 border-t border-line bg-bar px-2 pb-[env(safe-area-inset-bottom)] sm:hidden"
      >
        {primary.map((tab) => {
          const Icon = tab.icon;
          return (
            <NavLink
              key={tab.label}
              to={tab.to(projectId)}
              end={tab.end}
              data-testid={testIdOf(tab.label)}
              className={({ isActive }) => itemClass(isActive)}
            >
              <Icon aria-hidden className="size-5 shrink-0" />
              <span className="max-w-full truncate">{tab.label}</span>
              {tab.countsWaiting && listed && (
                <WaitingCount
                  projectId={projectId}
                  testId="Nav.BottomTabs.TodayCount"
                  className="absolute top-1.5 left-[calc(50%+6px)]"
                />
              )}
            </NavLink>
          );
        })}
        <DropdownMenu>
          <DropdownMenuTrigger asChild>
            <button
              type="button"
              data-testid="Nav.BottomTabs.More"
              aria-label={currentInMore ? `More: ${currentInMore.label}` : 'More'}
              className={cn(itemClass(Boolean(currentInMore)), 'cursor-pointer border-0 bg-transparent p-0')}
            >
              <Ellipsis aria-hidden className="size-5 shrink-0" />
              <span className="max-w-full truncate">{currentInMore?.label ?? 'More'}</span>
            </button>
          </DropdownMenuTrigger>
          <DropdownMenuContent
            side="top"
            align="end"
            className="max-h-[var(--radix-dropdown-menu-content-available-height)] min-w-[200px] overflow-y-auto"
          >
            <MoreItems projectId={projectId} items={overflow} isCurrent={isCurrent} />
          </DropdownMenuContent>
        </DropdownMenu>
      </nav>
    </>
  );
}

const testIdOf = (label: string) => `Nav.BottomTabs.${label.replace(/[^A-Za-z]/g, '')}`;
