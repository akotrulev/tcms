import { Link as RouterLink } from 'react-router-dom';
import type { UseQueryResult } from '@tanstack/react-query';
import type { AiWorkDone, DoneItem, HomeActivity } from '../../api/types';
import { Identifier } from '../../components/Identifier';
import { Badge } from '../../components/kit';
import { formatCount, formatDate, formatTimeOfDay } from '../../lib/format';
import { aiWorkKindLabels, doneKindLabels, homeActorName, labelForKey } from '../../lib/labels';
import { HomeRegion } from './HomeRegion';
import { doneHref } from './homeLinks';

const ROW = 'flex flex-wrap items-baseline gap-x-3 gap-y-0.5 py-1.5 text-[12.5px] text-ink';
const HEADING = 'm-0 mb-1 text-[12px] font-semibold text-ink-3';

export function DoneRegion({
  query,
  noProject,
}: {
  query: UseQueryResult<HomeActivity>;
  noProject: boolean;
}) {
  return (
    <HomeRegion
      testId="Home.Done"
      title="Done"
      query={query}
      noProject={noProject}
      isEmpty={({ done, aiWork }) => done.length === 0 && aiWork.length === 0}
      emptyTitle="Nothing was finished in this period"
    >
      {({ done, doneTotal, aiWork }) => (
        <div className="flex flex-col gap-3 py-3">
          {byDay(done).map(([day, items]) => (
            <div key={day}>
              <h3 className={HEADING}>{day}</h3>
              <ul className="m-0 list-none p-0">
                {items.map((item) => (
                  <Line key={lineKey(item)} item={item} />
                ))}
              </ul>
            </div>
          ))}
          {doneTotal > done.length && (
            <p className="m-0 text-[12px] text-ink-3" data-testid="Home.Done.Capped">
              {`Showing the newest ${formatCount(done.length)} of ${formatCount(doneTotal)}.`}
            </p>
          )}
          {aiWork.length > 0 && <AiWork lines={aiWork} />}
        </div>
      )}
    </HomeRegion>
  );
}

function Line({ item }: { item: DoneItem }) {
  const href = doneHref(item);
  const subject = (
    <>
      {item.issueKey !== null && (
        <>
          <Identifier>{item.issueKey}</Identifier>{' '}
        </>
      )}
      {item.title}
    </>
  );

  return (
    <li className={ROW} data-testid="Home.Done.Row">
      <span className="text-[11.5px] text-ink-4">{formatTimeOfDay(Date.parse(item.at))}</span>{' '}
      <span className="font-medium">{doneKindLabels[item.kind]}</span>{' '}
      <span className="min-w-0 flex-1">
        {href === null ? (
          subject
        ) : (
          <RouterLink
            to={href}
            className="text-inherit no-underline hover:text-steel hover:underline"
            data-testid="Home.Done.Link"
          >
            {subject}
          </RouterLink>
        )}
      </span>{' '}
      <Identifier variant="muted">{item.projectKey}</Identifier>{' '}
      <span className="text-ink-3">{`by ${homeActorName(item.by)}`}</span>{' '}
      {item.withAi && <Badge tone="steel">with AI</Badge>}
    </li>
  );
}

function AiWork({ lines }: { lines: AiWorkDone[] }) {
  return (
    <div data-testid="Home.Done.AiWork">
      <h3 className={HEADING}>AI work</h3>
      <ul className="m-0 list-none p-0">
        {lines.map((line) => (
          <li key={`${line.projectId}|${line.jobKind}`} className={ROW} data-testid="Home.Done.AiWork.Row">
            <span className="min-w-0 flex-1">
              {`${labelForKey(aiWorkKindLabels, line.jobKind)}: ${formatCount(line.count)}`}
            </span>{' '}
            <Identifier variant="muted">{line.projectKey}</Identifier>
          </li>
        ))}
      </ul>
    </div>
  );
}

/** Days are UTC, and the lines keep the order served: newest first. */
function byDay(items: DoneItem[]): [string, DoneItem[]][] {
  const days = new Map<string, DoneItem[]>();
  for (const item of items) {
    const day = formatDate(item.at);
    days.set(day, [...(days.get(day) ?? []), item]);
  }
  return [...days];
}

function lineKey(item: DoneItem): string {
  return [
    item.kind,
    item.projectId,
    item.issueKey ?? item.runId ?? item.testRunId ?? item.findingId ?? item.releaseId,
    item.at,
  ].join('|');
}
