/** Plan 046 — somebody else changed the finding since it was read: theirs beside what was typed. */
import type { ChangedPart } from './findingReport';

export function TheirChanges({
  parts,
  kept = 'What you typed is kept. Saving now sends yours.',
}: {
  parts: readonly ChangedPart[];
  /** What happens to what was typed, where the next press is not a save. */
  kept?: string;
}) {
  return (
    <div
      role="alert"
      className="rounded-lg border border-line bg-wash-2 px-3 py-2 text-[12.5px] text-ink"
      data-testid="Finding.TheirChanges"
    >
      <p className="m-0 font-semibold">Somebody else changed this finding</p>
      {parts.length > 0 && (
        <dl className="m-0 mt-1 flex flex-col gap-1">
          {parts.map((part) => (
            <div key={part.label}>
              <dt className="text-[11.5px] text-ink-3">{`Their ${part.label.toLowerCase()}`}</dt>
              <dd className="m-0 whitespace-pre-wrap break-words">{part.theirs}</dd>
            </div>
          ))}
        </dl>
      )}
      <p className="m-0 mt-1 text-ink-3">{kept}</p>
    </div>
  );
}
