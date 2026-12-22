/**
 * Plan 043, S2 — what the verdict drawer and the smoke test drawer share: the drawer itself, the choice
 * of result, the note, somebody else's check and the history.
 */
import { useRef, type ReactNode, type RefObject } from 'react';
import type { Attachment } from '../../api/types';
import type { FileActions } from '../../components/AttachmentView';
import { DataRegion, type DataRegionState } from '../../components/DataRegion';
import { MarkdownEditor } from '../../components/MarkdownEditor';
import { MarkdownText } from '../../components/MarkdownText';
import { Button, Dialog, DialogContent, DialogDescription, DialogTitle } from '../../components/ui';
import { formatDateTime } from '../../lib/format';

/* One set of test ids for both drawers: they are the same screen (S2). */
const TEST_ID = 'Verdict';

export function CheckDrawer({
  title,
  description,
  onClose,
  keepOpen,
  opener,
  fallback,
  children,
}: {
  title: ReactNode;
  description: ReactNode;
  onClose: () => void;
  /** Whether a press outside would lose something typed. */
  keepOpen: boolean;
  /** Takes the focus back when the drawer closes. */
  opener: HTMLElement | null;
  /** Takes it instead when the opener has gone. */
  fallback?: RefObject<HTMLElement | null>;
  children: ReactNode;
}) {
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogContent
        className="top-0 right-0 left-auto flex h-full max-w-lg translate-x-0 translate-y-0 flex-col gap-4 overflow-y-auto rounded-none"
        onInteractOutside={(event) => {
          if (keepOpen) event.preventDefault();
        }}
        onCloseAutoFocus={(event) => {
          event.preventDefault();
          (opener?.isConnected ? opener : fallback?.current)?.focus();
        }}
        data-testid={`${TEST_ID}.Drawer`}
      >
        <header className="flex items-start gap-3">
          <div className="min-w-0 flex-1">
            <DialogTitle>{title}</DialogTitle>
            <DialogDescription>{description}</DialogDescription>
          </div>
          <Button size="sm" variant="quiet" onClick={onClose} data-testid={`${TEST_ID}.CloseButton`}>
            Close
          </Button>
        </header>
        {children}
      </DialogContent>
    </Dialog>
  );
}

export function Choices({ legend, children }: { legend: string; children: ReactNode }) {
  return (
    <fieldset className="m-0 flex flex-wrap items-center gap-x-4 gap-y-1 border-0 p-0">
      <legend className="mb-1 p-0 text-[11.5px] text-ink-3">{legend}</legend>
      {children}
    </fieldset>
  );
}

export function Choice({
  name,
  label,
  checked,
  disabled,
  onChoose,
  testId,
}: {
  name: string;
  label: string;
  checked: boolean;
  disabled?: boolean;
  onChoose: () => void;
  testId: string;
}) {
  return (
    <label className="flex min-h-6 cursor-pointer items-center gap-1.5 text-[13px] text-ink has-disabled:cursor-not-allowed has-disabled:opacity-45">
      <input
        type="radio"
        name={name}
        className="accent-steel"
        checked={checked}
        disabled={disabled}
        onChange={onChoose}
        data-testid={testId}
      />
      {label}
    </label>
  );
}

export function NoteField({
  projectId,
  value,
  onChange,
  onBusyChange,
  placeholder,
}: {
  projectId: string;
  value: string;
  onChange: (value: string) => void;
  onBusyChange: (busy: boolean) => void;
  placeholder: string;
}) {
  return (
    <div data-testid={`${TEST_ID}.NoteEditor`}>
      <MarkdownEditor
        value={value}
        onChange={onChange}
        onBusyChange={onBusyChange}
        projectId={projectId}
        testId={`${TEST_ID}.Note`}
        label="Note"
        placeholder={placeholder}
      />
    </div>
  );
}

export function Refusal({ text }: { text: string | null }) {
  return (
    text && (
      <p role="alert" className="m-0 text-[12.5px] text-[color:var(--color-failed)]">
        {text}
      </p>
    )
  );
}

/** Somebody else recorded, or cleared, while the drawer was open. */
export function ChangedNotice({ headline, note }: { headline: string; note: string | null }) {
  return (
    <div
      role="alert"
      className="rounded-lg border border-line bg-wash-2 px-3 py-2 text-[12.5px] text-ink"
      data-testid={`${TEST_ID}.Changed`}
    >
      <p className="m-0 font-semibold">{headline}</p>
      {note && <MarkdownText text={note} attachments={[]} />}
      <p className="m-0 mt-1 text-ink-3">What you typed is kept. Saving now replaces theirs.</p>
    </div>
  );
}

/** What was recorded before, newest first. */
export function CheckHistory<Row extends { id: string }>({
  state,
  children,
}: {
  state: DataRegionState<Row[]>;
  children: (row: Row, heading: RefObject<HTMLHeadingElement | null>) => ReactNode;
}) {
  const heading = useRef<HTMLHeadingElement>(null);

  return (
    <section
      className="border-t border-line pt-3"
      aria-label="History"
      data-testid={`${TEST_ID}.History`}
    >
      <h3 ref={heading} tabIndex={-1} className="m-0 mb-2 text-[12.5px] font-semibold text-ink">
        History
      </h3>
      <DataRegion
        testId={`${TEST_ID}.HistoryRegion`}
        state={state}
        isEmpty={(rows) => rows.length === 0}
        empty={{ title: 'Nothing recorded yet' }}
      >
        {(rows) => (
          <ol className="m-0 flex list-none flex-col gap-3 p-0">
            {rows.map((row) => (
              <li key={row.id} className="flex flex-col gap-1">
                {children(row, heading)}
              </li>
            ))}
          </ol>
        )}
      </DataRegion>
    </section>
  );
}

/** One check: its result, who and when, and its note with the files the note names. */
export function CheckEntry({
  result,
  checked,
  by,
  at,
  note,
  attachments,
  actions,
}: {
  result: string;
  checked?: string;
  by: string;
  at: string;
  note: string | null;
  attachments: Attachment[];
  actions?: FileActions;
}) {
  return (
    <>
      <p className="m-0 flex flex-wrap items-center gap-x-2 text-[12px] text-ink-3">
        <strong className="text-ink">{result}</strong>
        {checked && <span>{checked}</span>}
        <span>{`by ${by}`}</span>
        <span>{formatDateTime(at)}</span>
      </p>
      {note && <MarkdownText text={note} attachments={attachments} actions={actions} />}
    </>
  );
}
