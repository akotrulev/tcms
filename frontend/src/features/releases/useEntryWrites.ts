/**
 * Plan 044, S2 — the entries being edited and saved. They are held for the whole part, not by the
 * row that draws them, so a read that moves a row keeps what was typed.
 */
import { useState } from 'react';
import { ApiError } from '../../api/client';
import { useSavePackEntry } from '../../api/queries';
import type { PackEntry, PackEntryInput, ReleasePack } from '../../api/types';
import { refusalText } from '../../lib/refusalText';
import { draftInput, draftOf, type EntryDraft, type PartAddress } from './packView';

type Refused = (text: string, theirs: PackEntry | null) => void;

const without = <T>(record: Readonly<Record<string, T>>, key: string): Record<string, T> =>
  Object.fromEntries(Object.entries(record).filter(([of]) => of !== key));

export function useEntryWrites(
  releaseId: string,
  { areaId, part }: PartAddress,
  rereadPack: () => Promise<{ data?: ReleasePack; isError: boolean }>,
) {
  const save = useSavePackEntry(releaseId, areaId, part);
  const [drafts, setDrafts] = useState<Readonly<Record<string, EntryDraft>>>({});
  const [refusals, setRefusals] = useState<Readonly<Record<string, string>>>({});
  const [saving, setSaving] = useState<ReadonlySet<string>>(new Set());

  const patch = (key: string, change: Partial<EntryDraft>) =>
    setDrafts((current) =>
      current[key] ? { ...current, [key]: { ...current[key], ...change } } : current,
    );
  const close = (key: string) => setDrafts((current) => without(current, key));

  const send = async (key: string, input: PackEntryInput, saved: () => void, refused: Refused) => {
    setRefusals((current) => without(current, key));
    setSaving((current) => new Set(current).add(key));
    try {
      await save.mutateAsync({ key, input });
      saved();
    } catch (error) {
      if (!(error instanceof ApiError && error.problemType === 'entry-changed')) {
        refused(refusalText(error), null);
        return;
      }
      const read = await rereadPack();
      const theirs = read.data?.issues.find((issue) => issue.key === key)?.entry;
      refused(refusalText(error), read.isError ? null : (theirs ?? null));
    } finally {
      setSaving((current) => new Set([...current].filter((of) => of !== key)));
    }
  };

  return {
    drafts,
    refusals,
    saving,
    edit: (key: string, entry: PackEntry | null) =>
      setDrafts((current) => ({ ...current, [key]: draftOf(entry) })),
    change: (key: string, next: EntryDraft) => patch(key, next),
    cancel: close,
    submit: (key: string) => {
      const draft = drafts[key];
      if (!draft) return;
      patch(key, { refusal: null });
      void send(
        key,
        draftInput(draft),
        () => close(key),
        /* Theirs is what the next save replaces, so it names their version. */
        (text, theirs) =>
          patch(key, theirs ? { theirs, lockVersion: theirs.lockVersion } : { refusal: text }),
      );
    },
    toggleEvidence: (key: string, entry: PackEntry) =>
      void send(
        key,
        draftInput({ ...draftOf(entry), evidenceOnly: !entry.evidenceOnly }),
        () => {},
        (text) => setRefusals((current) => ({ ...current, [key]: text })),
      ),
  };
}
