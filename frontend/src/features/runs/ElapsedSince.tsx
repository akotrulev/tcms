import { useEffect, useState } from 'react';
import { formatDateTime, formatDuration } from '../../lib/format';

/**
 * How long the run has been open, from the run's `startedAt` and never from when this tab opened.
 * It ticks by the minute: a seconds counter is motion in the corner of the eye for a whole session.
 */
export function ElapsedSince({ startedAt }: { startedAt: string }) {
  const [now, setNow] = useState(() => Date.now());

  useEffect(() => {
    const id = setInterval(() => setNow(Date.now()), 60_000);
    return () => clearInterval(id);
  }, []);

  const elapsed = Math.max(0, now - new Date(startedAt).getTime());
  return (
    <span
      className="hidden font-mono text-[11.5px] tabular-nums text-ink-4 lg:inline"
      title={`This run started at ${formatDateTime(startedAt)}`}
      data-testid="Execution.Elapsed"
    >
      {formatDuration(elapsed)}
    </span>
  );
}
