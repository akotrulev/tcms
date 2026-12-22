import { TriangleAlert } from 'lucide-react';

/** A need whose needed end has not got as far as the needing one (plan 042): the icon and the word. */
export function BehindMark() {
  return (
    <span className="inline-flex flex-none items-center gap-1 font-semibold text-[color:var(--color-blocked)]">
      <TriangleAlert aria-hidden className="size-3 flex-none" />
      behind
    </span>
  );
}
