import { Ban, Check, History, X, type LucideIcon } from 'lucide-react';

import type { ReleaseCaseOutcome } from '../../api/types';
import { cn } from '../../lib/cn';

/** Each result has its own shape as well as its own colour: a filled icon, or an empty dashed box. */
const MARKS: Record<ReleaseCaseOutcome, { icon: LucideIcon | null; className: string }> = {
  PASSED: { icon: Check, className: 'bg-[color:var(--color-passed)] text-panel' },
  FAILED: { icon: X, className: 'bg-[color:var(--color-failed)] text-panel' },
  BLOCKED_OR_SKIPPED: { icon: Ban, className: 'bg-[color:var(--color-blocked)] text-panel' },
  NOT_RUN: { icon: null, className: 'border-[1.5px] border-dashed border-ink-3' },
  STALE: {
    icon: History,
    className:
      'border-[1.5px] border-dashed border-[color:var(--color-retest)] text-[color:var(--color-retest)]',
  },
};

export function OutcomeMark({ outcome }: { outcome: ReleaseCaseOutcome }) {
  const { icon: Icon, className } = MARKS[outcome];
  return (
    <span aria-hidden className={cn('grid size-[26px] place-items-center rounded-md', className)}>
      {Icon && <Icon className="size-3.5" strokeWidth={2.6} />}
    </span>
  );
}
