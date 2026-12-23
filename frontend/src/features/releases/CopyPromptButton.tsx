/**
 * Plan 044, S1 and S2 — copy one part's prompt, read as it is at the press. Where the clipboard is
 * refused, the prompt is shown selected, to copy by hand.
 */
import { useRef, useState } from 'react';
import { usePackPrompt } from '../../api/queries';
import {
  Button,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Textarea,
} from '../../components/ui';
import { toast } from '../../notifications/toast';
import type { PartAddress } from './packView';

export function CopyPromptButton({
  releaseId,
  areaId,
  part,
  testId,
  label,
}: PartAddress & {
  releaseId: string;
  testId: string;
  /** The button's name where several stand on one page. */
  label?: string;
}) {
  const readPrompt = usePackPrompt(releaseId, areaId, part);
  const [reading, setReading] = useState(false);
  const [byHand, setByHand] = useState<string | null>(null);

  const button = useRef<HTMLButtonElement>(null);

  const copy = async () => {
    if (reading) return;
    setReading(true);
    const read = readPrompt().then(({ text }) => text);
    try {
      await writeToClipboard(read);
      toast('Prompt copied', { variant: 'success' });
    } catch {
      /* A failed read has raised its notification and there is no prompt to show. */
      setByHand(await read.catch(() => null));
    } finally {
      setReading(false);
    }
  };

  return (
    <>
      <Button
        ref={button}
        size="sm"
        aria-label={label}
        aria-busy={reading}
        onClick={() => void copy()}
        data-testid={testId}
      >
        Copy prompt
      </Button>
      <Dialog open={byHand !== null} onOpenChange={(open) => !open && setByHand(null)}>
        <DialogContent
          className="max-w-2xl"
          data-testid={`${testId}.ByHand`}
          onCloseAutoFocus={(event) => {
            event.preventDefault();
            button.current?.focus();
          }}
        >
          <DialogHeader>
            <DialogTitle>Copy the prompt</DialogTitle>
            <DialogDescription>
              Your browser blocked the clipboard. The prompt is selected: copy it by hand.
            </DialogDescription>
          </DialogHeader>
          <Textarea
            autoFocus
            readOnly
            aria-label="Prompt"
            className="mt-3 h-64 font-mono"
            value={byHand ?? ''}
            onFocus={(event) => event.target.select()}
            data-testid={`${testId}.Text`}
          />
          <DialogFooter>
            <Button onClick={() => setByHand(null)} data-testid={`${testId}.Close`}>
              Close
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

/**
 * Called within the press, with the text still on its way: Safari refuses a write that waits for a
 * request first. Rejects where there is no clipboard (an insecure origin) or it says no.
 */
async function writeToClipboard(text: Promise<string>): Promise<void> {
  if (typeof ClipboardItem === 'undefined') {
    await navigator.clipboard.writeText(await text);
    return;
  }
  const blob = text.then((value) => new Blob([value], { type: 'text/plain' }));
  await navigator.clipboard.write([new ClipboardItem({ 'text/plain': blob })]);
}
