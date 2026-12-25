import { Play } from 'lucide-react';
import { Link as RouterLink, useLocation } from 'react-router-dom';
import type { TodayItem } from '../../api/types';
import { PermissionGate } from '../../components/PermissionGate';
import { Button } from '../../components/ui';
import { useStartTesting } from '../runs/useStartTesting';
import { todayActionLabel, todayHref } from './todayLinks';

interface ItemActionProps {
  item: TodayItem;
  testId: string;
  /** The next-up card's one main button. */
  prominent?: boolean;
}

/** An item's one action: a run of its cases is started here, everything else is a link. */
export function ItemAction(props: ItemActionProps) {
  if (props.item.kind === 'CASES_TO_RUN') return <StartTestingAction {...props} />;

  const { item, testId, prominent } = props;
  const label = todayActionLabel(item);

  return (
    <Button asChild variant={prominent ? 'primary' : 'ghost'}>
      <RouterLink
        to={todayHref(item)}
        aria-label={`${label}: ${item.issueKey ?? item.title}`}
        data-testid={testId}
        className="no-underline"
      >
        {label}
      </RouterLink>
    </Button>
  );
}

function StartTestingAction({ item, testId, prominent }: ItemActionProps) {
  const { pathname, search } = useLocation();
  const { start, starting, refused } = useStartTesting();
  const label = todayActionLabel(item);

  return (
    <>
      <PermissionGate projectId={item.projectId} permission="result:submit">
        {({ allowed, reason }) => (
          <Button
            variant={prominent ? 'primary' : 'ghost'}
            disabled={!allowed || starting}
            title={allowed ? undefined : reason}
            aria-label={`${label}: ${item.issueKey ?? item.title}`}
            onClick={() => start({ item, from: `${pathname}${search}` })}
            data-testid={testId}
          >
            <Play aria-hidden className="size-3.5" />
            {starting ? 'Starting…' : label}
          </Button>
        )}
      </PermissionGate>
      {refused && (
        <div
          role="alert"
          className="order-last flex basis-full flex-wrap items-center gap-2 text-[12.5px] text-ink"
          data-testid="Today.Refusal"
        >
          <span>{refused.text}</span>
          {refused.runAnyway && (
            <Button size="sm" onClick={refused.runAnyway} data-testid="Today.RunAnywayButton">
              Run anyway
            </Button>
          )}
        </div>
      )}
    </>
  );
}
