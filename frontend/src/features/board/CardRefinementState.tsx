import { ClipboardList, Clock, KeyRound, Sparkles } from 'lucide-react';
import { Link as RouterLink } from 'react-router-dom';
import { cardRefinementOf, type CardRefinement, type RefinementCards } from './refinementCards';

const ICONS = {
  PROPOSING: Sparkles,
  NEEDS_KEY: KeyRound,
  WAITING: Clock,
  TO_REVIEW: ClipboardList,
} satisfies Record<CardRefinement['kind'], typeof Sparkles>;

/** The card foot's line (048, S2): an icon and words. A card with nothing to show draws none. */
export function CardRefinementState({
  issueKey,
  waiting,
  refinement,
  testId,
}: {
  issueKey: string;
  waiting: number;
  refinement: RefinementCards;
  testId: string;
}) {
  const state = cardRefinementOf(waiting, refinement.jobOf.get(issueKey), refinement.hasKey);
  if (!state) return null;
  const Icon = ICONS[state.kind];

  return (
    <p data-testid={testId} className="m-0 mt-1.5 flex min-w-0 items-center gap-1 text-[11.5px] leading-[1.4] text-ink-2">
      <Icon aria-hidden size={12} className="flex-none text-steel" />
      {state.kind === 'NEEDS_KEY' ? (
        <RouterLink to="/account/ai" className="min-w-0 truncate text-steel underline" data-testid={`${testId}.KeyLink`}>
          {state.words}
        </RouterLink>
      ) : (
        <span className="min-w-0 truncate" title={state.words}>
          {state.words}
        </span>
      )}
    </p>
  );
}
