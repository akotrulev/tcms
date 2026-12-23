/** Plan 046, S3 — a finding's files: those it holds, and the drafts a save adds to them. */
import { useEffect, useRef, useState, type RefObject } from 'react';
import { useRemoveFindingFile, useUploadDraft } from '../../api/queries';
import type { Attachment, Finding } from '../../api/types';
import { AttachmentView } from '../../components/AttachmentView';
import { Panel } from '../../components/PageHeader';
import { Button } from '../../components/ui';
import { uploadRefusal } from '../../lib/attachments';
import { uploadFailureSentence } from '../../lib/describeError';
import { FileRemoveButton } from '../tracker/RemoveFileButton';

const TEST_ID = 'Finding.Files';

export function FindingFiles({
  projectId,
  releaseId,
  finding,
  citedIds,
  removable,
}: {
  projectId: string;
  releaseId: string;
  finding: Finding;
  /** The cited result's files, which are not removed here. Undefined while they are not known. */
  citedIds: ReadonlySet<string> | undefined;
  removable: boolean;
}) {
  const remove = useRemoveFindingFile(projectId, releaseId, finding.id);
  const list = useRef<HTMLDivElement>(null);

  return (
    <Panel title="Files" testId={TEST_ID}>
      <div ref={list} tabIndex={-1} className="flex flex-col gap-2 text-[12.5px] text-ink-2">
        {finding.attachments.length === 0 && (
          <p className="m-0 text-ink-3">
            {finding.noFileReason ? `No file: ${finding.noFileReason}` : 'No file yet.'}
          </p>
        )}
        {finding.attachments.map((file) => (
          <AttachmentView
            key={file.id}
            attachment={file}
            alt={file.filename}
            actions={
              removable && citedIds && !citedIds.has(file.id)
                ? (attachment) => (
                    <RemoveButton
                      projectId={projectId}
                      attachment={attachment}
                      afterRemove={list}
                      remove={remove.mutateAsync}
                    />
                  )
                : undefined
            }
          />
        ))}
      </div>
    </Panel>
  );
}

function RemoveButton({
  projectId,
  attachment,
  afterRemove,
  remove,
}: {
  projectId: string;
  attachment: Attachment;
  afterRemove: RefObject<HTMLElement | null>;
  remove: (attachmentId: string) => Promise<unknown>;
}) {
  return (
    <FileRemoveButton
      projectId={projectId}
      attachment={attachment}
      testId={`${TEST_ID}.RemoveButton`}
      afterRemove={afterRemove}
      remove={remove}
      consequence="The file is deleted for everyone. Text that shows it will read “File removed”."
    />
  );
}

interface Sending {
  key: number;
  name: string;
  error: string | null;
}

/**
 * Files picked while a report is written. Each is stored as a draft at once; the save that names it is
 * what keeps it. The owner holds its save while one is going up or has failed.
 */
export function DraftFiles({
  projectId,
  drafts,
  onChange,
  onBusyChange,
}: {
  projectId: string;
  drafts: readonly Attachment[];
  onChange: (change: (current: Attachment[]) => Attachment[]) => void;
  onBusyChange: (busy: boolean) => void;
}) {
  const upload = useUploadDraft(projectId);
  const [sending, setSending] = useState<Sending[]>([]);
  const controllers = useRef(new Map<number, AbortController>());
  const nextKey = useRef(0);
  const busy = sending.length > 0;

  useEffect(() => onBusyChange(busy), [busy, onBusyChange]);
  useEffect(() => {
    const running = controllers.current;
    return () => running.forEach((controller) => controller.abort());
  }, []);

  const drop = (key: number) => {
    controllers.current.get(key)?.abort();
    controllers.current.delete(key);
    setSending((current) => current.filter((item) => item.key !== key));
  };

  const send = (file: File) => {
    const key = ++nextKey.current;
    const refusal = uploadRefusal(file);
    setSending((current) => [...current, { key, name: file.name, error: refusal }]);
    if (refusal) return;
    const controller = new AbortController();
    controllers.current.set(key, controller);
    upload.mutateAsync({ file, signal: controller.signal, onProgress: () => {} }).then(
      (stored) => {
        if (controller.signal.aborted) return;
        onChange((current) => [...current, stored]);
        drop(key);
      },
      (error: unknown) => {
        if (controller.signal.aborted) return;
        setSending((current) =>
          current.map((item) =>
            item.key === key ? { ...item, error: uploadFailureSentence(error) } : item,
          ),
        );
      },
    );
  };

  return (
    <div className="flex flex-col gap-1.5 text-[12.5px] text-ink-2">
      <label className="flex flex-col gap-1 text-[11.5px] text-ink-3">
        Add files to the finding
        <input
          type="file"
          multiple
          className="text-[12px] text-ink-2"
          onChange={(event) => {
            Array.from(event.target.files ?? []).forEach(send);
            event.target.value = '';
          }}
          data-testid={`${TEST_ID}.Input`}
        />
      </label>
      {(drafts.length > 0 || busy) && (
        <ul aria-label="Files to add" className="m-0 flex list-none flex-col gap-1 p-0">
          {drafts.map((draft) => (
            <li key={draft.id} className="flex flex-wrap items-center gap-2">
              <span className="break-all">{draft.filename}</span>
              <Button
                size="sm"
                variant="quiet"
                aria-label={`Do not add ${draft.filename}`}
                onClick={() => onChange((current) => current.filter((file) => file.id !== draft.id))}
                data-testid={`${TEST_ID}.DropDraft`}
              >
                Remove
              </Button>
            </li>
          ))}
          {sending.map((item) => (
            <li key={item.key} className="flex flex-wrap items-center gap-2">
              <span className="break-all">{item.name}</span>
              {item.error ? (
                <span role="alert" className="text-[color:var(--color-failed)]">
                  {item.error}
                </span>
              ) : (
                <span role="status" className="text-ink-3">
                  Uploading…
                </span>
              )}
              <Button
                size="sm"
                variant="quiet"
                aria-label={`${item.error ? 'Remove' : 'Cancel'} ${item.name}`}
                onClick={() => drop(item.key)}
                data-testid={`${TEST_ID}.DropUpload`}
              >
                {item.error ? 'Remove' : 'Cancel'}
              </Button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
