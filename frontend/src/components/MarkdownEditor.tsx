/**
 * A Markdown textarea that takes files: pasted, dropped or picked.
 *
 * Each file is uploaded as a draft at once. A placeholder line holds its place in the text, so it
 * lands where it was put however long it takes and whatever is typed meanwhile, and then becomes
 * `![name](attachment:<id>)`. The save that names it is what keeps it; a draft nothing names is swept
 * by the server.
 *
 * The owner is told while anything is uploading or has failed, and holds its save until then: a
 * placeholder is not text anybody meant to keep.
 */
import { Upload } from 'lucide-react';
import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { useUploadDraft } from '../api/queries';
import { altText, attachmentReference, namedForPaste, uploadRefusal } from '../lib/attachments';
import { uploadFailureSentence } from '../lib/describeError';
import { PermissionGate } from './PermissionGate';
import { Button, Textarea } from './ui';

interface Pending {
  key: number;
  file: File;
  /** The placeholder standing in the text, empty for a file that was never sent. */
  token: string;
  /** The token with the line breaks added around it, so that a cancel leaves the text as it was. */
  inserted: string;
  progress: number;
  error: string | null;
  retryable: boolean;
}

/** The text without a placeholder that will not become a file. */
function withoutPlaceholder(text: string, { token, inserted }: Pending): string {
  for (const spelling of [inserted, `${token}\n`, `\n${token}`, token]) {
    if (spelling && text.includes(spelling)) return text.replace(spelling, () => '');
  }
  return text;
}

/**
 * The character of `field`'s text under the pointer. Null where the browser cannot say, which leaves
 * a dropped file at the cursor.
 */
function offsetAt(field: HTMLTextAreaElement, x: number, y: number): number | null {
  const position = document.caretPositionFromPoint?.(x, y);
  return position?.offsetNode === field ? position.offset : null;
}

export function MarkdownEditor({
  value,
  onChange,
  onBusyChange,
  projectId,
  testId,
  id,
  label,
  placeholder,
  autoFocus,
}: {
  value: string;
  onChange: (value: string) => void;
  /** True while a file is uploading or has failed; the owner disables its save. */
  onBusyChange: (busy: boolean) => void;
  projectId: string;
  /** Locator root: the textarea is `<testId>.Editor`, the button `<testId>.AttachButton`. */
  testId: string;
  id?: string;
  /** The textarea's name where no `<label htmlFor={id}>` gives it one. */
  label?: string;
  placeholder?: string;
  autoFocus?: boolean;
}) {
  const upload = useUploadDraft(projectId);
  const [pending, setPending] = useState<Pending[]>([]);
  const pendingRef = useRef<Pending[]>([]);
  const textarea = useRef<HTMLTextAreaElement>(null);
  const picker = useRef<HTMLInputElement>(null);
  const controllers = useRef(new Map<number, AbortController>());
  const nextKey = useRef(0);
  // Uploads finish long after the render that started them, and must edit the text as it is then,
  // through the owner's callbacks as they are then.
  const latest = useRef(value);
  const caret = useRef<[number, number] | null>(null);
  const owner = useRef({ onChange, onBusyChange });

  useLayoutEffect(() => {
    latest.current = value;
    owner.current = { onChange, onBusyChange };
    if (caret.current) {
      textarea.current?.setSelectionRange(...caret.current);
      caret.current = null;
    }
  }, [value, onChange, onBusyChange]);

  // A file picked before the textarea is touched goes after the text, not in front of it.
  useLayoutEffect(() => {
    const end = textarea.current?.value.length ?? 0;
    textarea.current?.setSelectionRange(end, end);
  }, []);

  useEffect(() => {
    const running = controllers.current;
    return () => {
      running.forEach((controller) => controller.abort());
      owner.current.onBusyChange(false);
    };
  }, []);

  function commit(next: Pending[]) {
    pendingRef.current = next;
    setPending(next);
    owner.current.onBusyChange(next.length > 0);
  }

  function change(next: string) {
    latest.current = next;
    owner.current.onChange(next);
  }

  const patch = (key: number, fields: Partial<Pending>) =>
    commit(pendingRef.current.map((item) => (item.key === key ? { ...item, ...fields } : item)));

  const drop = (key: number) => {
    controllers.current.delete(key);
    commit(pendingRef.current.filter((item) => item.key !== key));
  };

  /** Puts the reference where the placeholder stands, and leaves the caret with the words it was in. */
  function land(token: string, reference: string) {
    const text = latest.current;
    const at = text.indexOf(token);
    if (at < 0) {
      // Somebody typed over the placeholder. The file arrived, so it is named at the end.
      change(text ? `${text}\n${reference}` : reference);
      return;
    }
    const field = textarea.current;
    if (field) {
      const move = (position: number) =>
        position <= at
          ? position
          : Math.max(at + reference.length, position + reference.length - token.length);
      caret.current = [move(field.selectionStart), move(field.selectionEnd)];
    }
    change(text.slice(0, at) + reference + text.slice(at + token.length));
  }

  function send(item: Pending) {
    const controller = new AbortController();
    controllers.current.set(item.key, controller);
    upload
      .mutateAsync({
        file: item.file,
        signal: controller.signal,
        onProgress: (progress) => patch(item.key, { progress }),
      })
      .then(
        (stored) => {
          if (controller.signal.aborted) return;
          land(item.token, attachmentReference(stored));
          drop(item.key);
        },
        (error: unknown) => {
          if (controller.signal.aborted) return;
          patch(item.key, { error: uploadFailureSentence(error) });
        },
      );
  }

  /** `at` is where the files were dropped; without it they replace the selection. */
  function add(files: File[], at: number | null = null) {
    const added = files.map((file): Pending => {
      const key = ++nextKey.current;
      const refusal = uploadRefusal(file);
      return {
        key,
        file,
        token: refusal ? '' : `![Uploading ${altText(file.name)}…](upload:${key})`,
        inserted: '',
        progress: 0,
        error: refusal,
        retryable: !refusal,
      };
    });
    const sent = added.filter((item) => !item.error);

    if (sent.length > 0) {
      const text = latest.current;
      const start = at ?? textarea.current?.selectionStart ?? text.length;
      const end = at ?? textarea.current?.selectionEnd ?? start;
      const before = text.slice(0, start);
      const after = text.slice(end);
      const lead = before && !before.endsWith('\n') ? '\n' : '';
      const trail = after && !after.startsWith('\n') ? '\n' : '';
      const lines = sent.map((item) => item.token).join('\n');
      if (sent.length === 1) sent[0].inserted = lead + lines + trail;
      const behind = start + lead.length + lines.length;
      caret.current = [behind, behind];
      change(before + lead + lines + trail + after);
    }

    commit([...pendingRef.current, ...added]);
    sent.forEach(send);
  }

  function discard(item: Pending) {
    controllers.current.get(item.key)?.abort();
    if (item.token) change(withoutPlaceholder(latest.current, item));
    drop(item.key);
    textarea.current?.focus();
  }

  function retry(item: Pending) {
    patch(item.key, { error: null, progress: 0 });
    send(item);
    textarea.current?.focus();
  }

  return (
    <div className="flex flex-col gap-2">
      <Textarea
        ref={textarea}
        id={id}
        aria-label={label}
        placeholder={placeholder}
        autoFocus={autoFocus}
        className="field-sizing-content max-h-[60vh] min-h-28 font-mono"
        value={value}
        data-testid={`${testId}.Editor`}
        onChange={(event) => change(event.target.value)}
        onPaste={(event) => {
          const files = Array.from(event.clipboardData.files);
          if (files.length === 0) return;
          event.preventDefault();
          add(files.map(namedForPaste));
        }}
        onDragOver={(event) => {
          if (event.dataTransfer.types.includes('Files')) event.preventDefault();
        }}
        onDrop={(event) => {
          const files = Array.from(event.dataTransfer.files);
          if (files.length === 0) return;
          event.preventDefault();
          add(files, offsetAt(event.currentTarget, event.clientX, event.clientY));
        }}
      />

      <div className="flex flex-wrap items-center gap-2">
        <PermissionGate projectId={projectId} permission="issue:write">
          {({ allowed }) => (
            <Button
              size="sm"
              disabled={!allowed}
              onClick={() => picker.current?.click()}
              data-testid={`${testId}.AttachButton`}
            >
              <Upload aria-hidden className="size-3.5" />
              Attach a file
            </Button>
          )}
        </PermissionGate>
        <span className="text-[11.5px] text-ink-4">Paste or drop a file into the text. Markdown.</span>
        <input
          ref={picker}
          type="file"
          multiple
          hidden
          data-testid={`${testId}.Input`}
          onChange={(event) => {
            add(Array.from(event.target.files ?? []));
            // Cleared so that picking the same file again fires `change`.
            event.target.value = '';
          }}
        />
      </div>

      {pending.length > 0 && (
        <ul aria-label="Uploads" className="m-0 flex list-none flex-col gap-1 p-0">
          {pending.map((item) => (
            <li
              key={item.key}
              data-testid="Upload.Placeholder"
              className="flex flex-wrap items-center gap-2 rounded-md border border-line px-2 py-1 text-[12px]"
            >
              <span className="min-w-0 break-all text-ink-2">{item.file.name}</span>
              {item.error ? (
                <>
                  <span role="alert" className="text-[color:var(--color-failed)]">
                    {item.error}
                  </span>
                  {item.retryable && (
                    <Button
                      size="sm"
                      onClick={() => retry(item)}
                      aria-label={`Retry ${item.file.name}`}
                      data-testid="Upload.Retry"
                    >
                      Retry
                    </Button>
                  )}
                  <Button
                    size="sm"
                    variant="quiet"
                    onClick={() => discard(item)}
                    aria-label={`Remove ${item.file.name}`}
                    data-testid="Upload.Remove"
                  >
                    Remove
                  </Button>
                </>
              ) : (
                <>
                  <progress
                    className="h-1.5 w-32 accent-steel"
                    max={1}
                    value={item.progress}
                    aria-label={`Uploading ${item.file.name}`}
                  />
                  <Button
                    size="sm"
                    variant="quiet"
                    onClick={() => discard(item)}
                    aria-label={`Cancel ${item.file.name}`}
                    data-testid="Upload.Cancel"
                  >
                    Cancel
                  </Button>
                </>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
