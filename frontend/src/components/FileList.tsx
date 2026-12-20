/** The files an owner holds that its text does not show, oldest first. Nothing when there are none. */
import type { Attachment } from '../api/types';
import { isReferenced } from '../lib/attachments';
import { FileCard, type FileActions } from './AttachmentView';

export function FileList({
  attachments,
  text,
  actions,
  testId,
}: {
  attachments: Attachment[];
  /** The owner's text: a file it names is shown there and not listed again. */
  text: string;
  actions?: FileActions;
  testId: string;
}) {
  const unnamed = attachments
    .filter((file) => !isReferenced(text, file.id))
    .sort((a, b) => a.uploadedAt.localeCompare(b.uploadedAt) || a.id.localeCompare(b.id));

  if (unnamed.length === 0) return null;

  return (
    <section data-testid={testId} aria-label="Files" className="mt-4 border-t border-line pt-3">
      <h3 className="m-0 mb-1 text-[12px] font-semibold text-ink">Files</h3>
      <ul className="m-0 list-none p-0">
        {unnamed.map((file) => (
          <li key={file.id}>
            <FileCard attachment={file} actions={actions} testId={`${testId}.Item`} />
          </li>
        ))}
      </ul>
    </section>
  );
}
