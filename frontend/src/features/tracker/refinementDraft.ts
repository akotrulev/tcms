/** Plan 048 — what a person typed over a proposed item, what an accept sends, and what a refusal names. */
import { ApiError } from '../../api/client';
import type { RefinementAcceptItem, RefinementItem, RefinementNeed } from '../../api/types';
import { refusalText } from '../../lib/refusalText';

export interface ItemDraft {
  title: string;
  description: string;
  typeId: string;
  /** Empty is "no stack". */
  stackId: string;
  /** One criterion per line. */
  criteria: string;
  needs: RefinementNeed[];
}

export const draftOf = (item: RefinementItem): ItemDraft => ({
  title: item.title,
  description: item.description ?? '',
  typeId: item.type?.id ?? '',
  stackId: item.stack?.id ?? '',
  criteria: item.criteria.join('\n'),
  needs: item.needs,
});

const lines = (text: string) => text.split('\n').map((line) => line.trim()).filter(Boolean);

/** An absent member keeps the proposed value, so only what the person changed is sent. */
export function acceptItem(item: RefinementItem, draft: ItemDraft | undefined): RefinementAcceptItem {
  const input: RefinementAcceptItem = { itemId: item.id };
  if (!draft) return input;
  const proposed = draftOf(item);
  if (draft.title !== proposed.title) input.title = draft.title;
  if (item.kind === 'CRITERION') return input;
  if (draft.description !== proposed.description) input.description = draft.description;
  if (draft.typeId !== proposed.typeId) input.typeId = draft.typeId;
  if (draft.stackId !== proposed.stackId) input.stackId = draft.stackId || null;
  if (draft.criteria !== proposed.criteria) input.criteria = lines(draft.criteria);
  if (draft.needs.length !== proposed.needs.length) {
    input.needs = draft.needs.map((need) =>
      need.itemId ? { itemId: need.itemId } : { issueKey: need.issueKey ?? undefined },
    );
  }
  return input;
}

export interface Refusal {
  /** Sentences by item id. */
  items: Partial<Record<string, string[]>>;
  /** What no single item owns. */
  general: string | null;
}

/** `items[n].field` and `itemIds[n]` name the n-th item sent; `sent` holds their ids in that order. */
export function readRefusal(error: unknown, sent: readonly string[]): Refusal {
  const items: Refusal['items'] = {};
  const other: string[] = [];
  const fields = error instanceof ApiError ? error.fieldErrors : null;
  for (const [field, messages] of Object.entries(fields ?? {})) {
    const id = sent[Number(/^(?:items|itemIds)\[(\d+)\]/.exec(field)?.[1])];
    if (id) items[id] = [...(items[id] ?? []), ...messages];
    else other.push(...messages);
  }
  const named = Object.keys(items).length > 0 || other.length > 0;
  return { items, general: named ? other.join(' ') || null : refusalText(error) };
}
