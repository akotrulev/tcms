import type { ReleaseStatus } from '../../api/types';

/**
 * The day a release is drawn on, by its state: an open release on its target date, a cut one on the
 * day it was cut, a closed one on the day it was closed. The roadmap's server rule, spelled once
 * for the calendar, which reads the release list and not the roadmap.
 *
 * `null` for an open release with no target date: it has no position, and the calendar leaves it
 * out rather than inventing a day.
 */
export function releaseDay(release: {
  status: ReleaseStatus;
  targetDate?: string | null;
  cutAt: string | null;
  closedAt: string | null;
}): string | null {
  if (release.status === 'CUT') return release.cutAt?.slice(0, 10) ?? null;
  if (release.status === 'CLOSED') return release.closedAt?.slice(0, 10) ?? null;
  return release.targetDate ?? null;
}
