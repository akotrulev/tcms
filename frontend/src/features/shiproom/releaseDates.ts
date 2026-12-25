import { formatDate, plural } from '../../lib/format';

const DAY = 86_400_000;

/** Monday-to-Friday days after today up to and including the target; null when it has passed. */
export function workingDaysLeft(targetDate: string, now = Date.now()): number | null {
  const target = Date.parse(`${targetDate.slice(0, 10)}T00:00:00Z`);
  const today = Math.floor(now / DAY) * DAY;
  if (target < today) return null;

  let days = 0;
  for (let day = today + DAY; day <= target; day += DAY) {
    const weekday = new Date(day).getUTCDay();
    if (weekday !== 0 && weekday !== 6) days += 1;
  }
  return days;
}

/** A release with no target date says so: no date is invented. */
export function targetLine(targetDate: string | null, now = Date.now()): string {
  if (!targetDate) return 'No target date';

  const left = workingDaysLeft(targetDate, now);
  if (left === null) return `Target date ${formatDate(targetDate)} has passed`;
  if (targetDate.slice(0, 10) === new Date(now).toISOString().slice(0, 10)) {
    return `Cut planned ${formatDate(targetDate)} · today`;
  }
  return `Cut planned ${formatDate(targetDate)} · ${plural(left, 'working day')} left`;
}
