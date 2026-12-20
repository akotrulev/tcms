/**
 * One stored file, shown the way its kind allows: a picture, a player, or a card to download.
 *
 * Nothing here points a tag at the API — a tag sends no bearer token — so a picture or a recording is
 * read as bytes and shown from an object URL. A file that could run is only ever saved
 * (`fileKind`). Markup is `div` throughout because {@link MarkdownText} places it where a paragraph
 * would be.
 */
import { useRef, useState, type ReactNode } from 'react';
import { useAttachmentBlob, useCancelAttachmentBlob } from '../api/queries';
import type { Attachment } from '../api/types';
import { fileKind, mediaType } from '../lib/attachments';
import { describeError } from '../lib/describeError';
import { formatBytes } from '../lib/format';
import { useNearViewport } from '../lib/useNearViewport';
import { useObjectUrl } from '../lib/useObjectUrl';
import { FileDownloadLink } from './FileDownloadLink';
import { ImageViewer } from './ImageViewer';
import { Button } from './ui';
import { Skeleton } from './ui/skeleton';

/** What the surface showing a file offers on it, beyond the download. */
export type FileActions = (attachment: Attachment) => ReactNode;

export function AttachmentView({
  attachment,
  alt,
  actions,
}: {
  attachment: Attachment;
  /** The words the text used for the file; the file's name when it used none. */
  alt: string;
  actions?: FileActions;
}) {
  const kind = fileKind(attachment);
  if (kind === 'image') {
    return <AttachmentImage attachment={attachment} alt={alt} actions={actions} />;
  }
  if (kind === 'video') return <AttachmentVideo attachment={attachment} actions={actions} />;
  return <FileCard attachment={attachment} actions={actions} />;
}

/** A file's name, which downloads it, its size, and whatever the surface adds. */
export function FileCard({
  attachment,
  actions,
  testId = 'Markdown.FileCard',
}: {
  attachment: Attachment;
  actions?: FileActions;
  testId?: string;
}) {
  return (
    <div
      data-testid={testId}
      className="my-1 flex max-w-[480px] flex-wrap items-center gap-2 rounded-lg border border-line px-3 py-2"
    >
      <FileLine attachment={attachment} testId={testId} />
      {actions?.(attachment)}
    </div>
  );
}

function FileLine({ attachment, testId }: { attachment: Attachment; testId: string }) {
  return (
    <div className="flex min-w-0 flex-1 flex-wrap items-center gap-x-2">
      <FileDownloadLink
        url={attachment.url}
        filename={attachment.filename}
        testId={`${testId}.Download`}
        className="min-w-0 break-all"
        cancellable
      />
      <span className="text-[12px] text-ink-3">{formatBytes(attachment.sizeBytes)}</span>
    </div>
  );
}

function Caption({
  attachment,
  actions,
  testId,
}: {
  attachment: Attachment;
  actions?: FileActions;
  testId: string;
}) {
  return (
    <div className="mt-1 flex flex-wrap items-center gap-2">
      <FileLine attachment={attachment} testId={testId} />
      {actions?.(attachment)}
    </div>
  );
}

function ReadFailure({ error, onRetry }: { error: unknown; onRetry: () => void }) {
  return (
    <div className="flex flex-col items-center gap-2 p-3 text-center">
      <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
        {describeError(error).body}
      </p>
      <Button size="sm" onClick={onRetry} data-testid="Markdown.File.Retry">
        Try again
      </Button>
    </div>
  );
}

/** The box is one size before, during and after the read, so nothing below it moves. */
function AttachmentImage({
  attachment,
  alt,
  actions,
}: {
  attachment: Attachment;
  alt: string;
  actions?: FileActions;
}) {
  const box = useRef<HTMLDivElement>(null);
  const near = useNearViewport(box);
  const blob = useAttachmentBlob(attachment.url, near);
  const src = useObjectUrl(blob.data, mediaType(attachment.contentType));

  return (
    <div data-testid="Markdown.Image" className="my-2 max-w-[480px]">
      <div
        ref={box}
        className="flex h-60 items-center justify-center overflow-hidden rounded-lg border border-line"
      >
        {blob.isError ? (
          <ReadFailure error={blob.error} onRetry={() => void blob.refetch()} />
        ) : src ? (
          <ImageViewer src={src} name={attachment.filename}>
            <img src={src} alt={alt} loading="lazy" className="max-h-full max-w-full object-contain" />
          </ImageViewer>
        ) : (
          <Skeleton aria-busy="true" aria-label={`Loading ${attachment.filename}`} className="size-full" />
        )}
      </div>
      <Caption attachment={attachment} actions={actions} testId="Markdown.Image" />
    </div>
  );
}

/**
 * A recording is read when somebody asks to play it, not when the page opens: it has to arrive whole
 * before it can play or skip, and it can be 100 MB.
 */
function AttachmentVideo({
  attachment,
  actions,
}: {
  attachment: Attachment;
  actions?: FileActions;
}) {
  const [wanted, setWanted] = useState(false);
  // An MP4 or WebM names a container; the codec inside may be one this browser does not have.
  const [unplayable, setUnplayable] = useState(false);
  const blob = useAttachmentBlob(attachment.url, wanted);
  const cancel = useCancelAttachmentBlob();
  const src = useObjectUrl(blob.data, mediaType(attachment.contentType));

  if (unplayable) return <FileCard attachment={attachment} actions={actions} />;

  return (
    <div data-testid="Markdown.Video" className="my-2 max-w-[640px]">
      <div className="flex aspect-video items-center justify-center overflow-hidden rounded-lg border border-line">
        {src ? (
          <video
            controls
            autoPlay={wanted}
            src={src}
            onError={() => setUnplayable(true)}
            aria-label={attachment.filename}
            className="size-full"
          />
        ) : blob.isError ? (
          <ReadFailure error={blob.error} onRetry={() => void blob.refetch()} />
        ) : wanted ? (
          <div className="flex flex-col items-center gap-2">
            <p role="status" className="m-0 text-[12.5px] text-ink-3">
              Loading {attachment.filename}…
            </p>
            <Button
              size="sm"
              data-testid="Markdown.Video.Cancel"
              onClick={() => {
                cancel(attachment.url);
                setWanted(false);
              }}
            >
              Cancel
            </Button>
          </div>
        ) : (
          <Button
            onClick={() => setWanted(true)}
            aria-label={`Play ${attachment.filename}`}
            data-testid="Markdown.Video.Play"
          >
            ▶ Play
          </Button>
        )}
      </div>
      <Caption attachment={attachment} actions={actions} testId="Markdown.Video" />
    </div>
  );
}
