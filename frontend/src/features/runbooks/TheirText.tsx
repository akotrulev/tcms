/** What somebody else saved while the reader was typing: theirs is shown, and what was typed is kept. */
import type { UserRef } from '../../api/types';
import { MarkdownText } from '../../components/MarkdownText';
import { Banner } from '../../components/kit';
import { formatDateTime } from '../../lib/format';

export function TheirText({
  writtenBy,
  writtenAt,
  title,
  body,
}: {
  writtenBy: UserRef;
  writtenAt: string;
  /** Absent for the notes, which have none. */
  title?: string;
  body: string;
}) {
  return (
    <Banner tone="warn" data-testid="Runbook.ChangedByOther">
      <div role="alert" className="flex min-w-0 flex-col gap-1">
        <p className="m-0 font-semibold text-ink">
          {`${writtenBy.displayName} saved this ${formatDateTime(writtenAt)}, after you read it.`}
        </p>
        <p className="m-0">Yours is kept below. Saving again replaces their text with yours.</p>
        {title !== undefined && <p className="m-0 text-ink">{`Their title: ${title}`}</p>}
        <MarkdownText text={body} attachments={[]} />
      </div>
    </Banner>
  );
}
