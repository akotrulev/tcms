import { ArrowRight } from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';
import { useReleaseProof } from '../../api/queries';
import type { ReleaseProof, Stack } from '../../api/types';
import { DataRegion } from '../../components/DataRegion';
import { formatCount, formatDate, percentOf } from '../../lib/format';
import { HomeSkeleton } from '../dashboard/HomeRegion';
import { AddStackHint } from '../releases/AddStackHint';
import { SprintStackPicker } from '../releases/SprintStackPicker';
import { useSprint } from '../releases/useSprint';

const LINK =
  'inline-flex items-center gap-1.5 text-[13px] font-medium text-steel no-underline hover:underline ' +
  'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]';

/** Each stack's open release at a glance; `?stack=` narrows it to one. */
export function SprintPulse({ projectId }: { projectId: string }) {
  const sprint = useSprint(projectId, { allStacks: true });
  const shown = sprint.stack ? [sprint.stack] : sprint.stacks;

  return (
    <aside
      aria-label="Sprint pulse"
      data-testid="Today.Pulse"
      className="flex min-w-0 flex-[1_1_18rem] flex-col gap-4 rounded-2xl border border-line bg-panel p-5"
    >
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="m-0 text-[14px] font-semibold text-ink">Sprint pulse</h2>
        <SprintStackPicker sprint={sprint} testId="Today.Pulse.StackPicker" />
      </div>
      <DataRegion
        testId="Today.Pulse.Content"
        state={{ ...sprint.state, refetch: () => void sprint.state.refetch() }}
        isEmpty={(stacks) => stacks.length === 0}
        empty={{
          kind: 'by-design',
          title: 'No stack yet',
          action: <AddStackHint projectId={projectId} testId="Today.Pulse.AddStack" />,
        }}
        skeleton={<HomeSkeleton />}
      >
        {() => (
          <ul className="m-0 flex list-none flex-col gap-5 p-0">
            {shown.map((stack) => (
              <StackPulse key={stack.id} projectId={projectId} stack={stack} />
            ))}
          </ul>
        )}
      </DataRegion>
    </aside>
  );
}

function StackPulse({ projectId, stack }: { projectId: string; stack: Stack }) {
  const release = stack.openRelease;
  const proof = useReleaseProof(release?.id);
  const at = `?stack=${encodeURIComponent(stack.id)}`;

  return (
    <li className="flex flex-col gap-2.5" data-testid="Today.Pulse.Stack">
      <div>
        <h3 className="m-0 text-[13px] font-semibold text-ink">
          {release ? `${stack.name} ${release.version}` : stack.name}
        </h3>
        <p className="m-0 text-[12px] text-ink-2">
          {!release && 'No open release'}
          {release &&
            (release.targetDate ? `Target ${formatDate(release.targetDate)}` : 'No target date')}
        </p>
      </div>
      {release && (
        <DataRegion
          testId="Today.Pulse.Proof"
          state={{ ...proof, refetch: () => void proof.refetch() }}
          isEmpty={(data) => data.totals.issues === 0}
          empty={{ kind: 'by-design', title: 'No story in this release yet' }}
          skeleton={<HomeSkeleton />}
        >
          {(data) => <Figures totals={data.totals} />}
        </DataRegion>
      )}
      <div className="flex flex-wrap gap-x-4 gap-y-1">
        <RouterLink
          to={`/projects/${projectId}/board${at}`}
          className={LINK}
          data-testid="Today.Pulse.BoardLink"
        >
          Open the board <ArrowRight aria-hidden className="size-3.5" />
        </RouterLink>
        <RouterLink
          to={`/projects/${projectId}/ship-room${at}`}
          className={LINK}
          data-testid="Today.Pulse.ShipRoomLink"
        >
          Can we cut? <ArrowRight aria-hidden className="size-3.5" />
        </RouterLink>
      </div>
    </li>
  );
}

function Figures({ totals }: { totals: ReleaseProof['totals'] }) {
  return (
    <dl className="m-0 flex flex-col gap-2 text-[13px]">
      <Figure label="Built" count={totals.built} of={totals.issues} />
      <Figure label="Proven" count={totals.proven} of={totals.issues} />
      <div className="flex justify-between gap-3">
        <dt className="text-ink-2">Failing</dt>
        <dd className="identifier m-0 font-semibold text-ink">{formatCount(totals.failing)}</dd>
      </div>
    </dl>
  );
}

function Figure({ label, count, of }: { label: string; count: number; of: number }) {
  return (
    <div className="flex flex-wrap justify-between gap-x-3 gap-y-1">
      <dt className="text-ink-2">{label}</dt>
      <dd className="identifier m-0 font-semibold text-ink">{`${formatCount(count)} of ${formatCount(of)}`}</dd>
      <dd aria-hidden className="m-0 h-1.5 basis-full overflow-hidden rounded-full bg-wash-3">
        <span className="block h-full bg-steel" style={{ width: `${percentOf(count, of) ?? 0}%` }} />
      </dd>
    </div>
  );
}
