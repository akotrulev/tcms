/**
 * Plan 045 — one runbook test as it was run: what it came out as, what was seen and its files. The run
 * page and the issue page's Testing section draw it.
 */
import type { ReactNode, Ref } from 'react';
import type { Attachment, RunResult } from '../../api/types';
import { AttachmentView } from '../../components/AttachmentView';
import { checkedSurfaceLabels } from '../../lib/labels';
import { OutcomeMark } from './RunMarks';

export function RunResultView({
  result,
  testId,
  ref,
  fileActions,
  children,
}: {
  result: RunResult;
  /** Locator of each file: `<testId>.Attachment`. */
  testId: string;
  ref?: Ref<HTMLLIElement>;
  fileActions?: (attachment: Attachment) => ReactNode;
  children?: ReactNode;
}) {
  return (
    <li ref={ref} tabIndex={ref ? -1 : undefined} className="flex flex-col gap-1">
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-ink">
        <span className="font-mono text-[12px]">{result.key}</span>
        <span>{result.title}</span>
        <OutcomeMark outcome={result.outcome} />
        {result.checked && (
          <span className="text-[11.5px] text-ink-3">{checkedSurfaceLabels[result.checked]}</span>
        )}
      </p>
      <p className="m-0 whitespace-pre-wrap break-words">{result.observed}</p>
      {result.attachments.map((file) => (
        <div key={file.id} data-testid={`${testId}.Attachment`}>
          <AttachmentView attachment={file} alt={file.filename} actions={fileActions} />
        </div>
      ))}
      {children}
    </li>
  );
}
