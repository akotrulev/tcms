import type { ReactNode } from 'react';
import { Banner } from './kit';
import { Button, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from './ui';

/** One destructive act, named, before it happens. */
export function ConfirmDialog({
  open,
  title,
  body,
  confirmLabel,
  busy,
  failure,
  onConfirm,
  onClose,
  testId,
  confirmTestId = `${testId}.Submit`,
  onCloseAutoFocus,
}: {
  open: boolean;
  title: string;
  body: ReactNode;
  confirmLabel: string;
  busy: boolean;
  failure?: string;
  onConfirm: () => void;
  onClose: () => void;
  testId: string;
  confirmTestId?: string;
  /** For a caller that opens this without a `DialogTrigger`, to put focus back itself. */
  onCloseAutoFocus?: (event: Event) => void;
}) {
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()}>
      <DialogContent data-testid={testId} onCloseAutoFocus={onCloseAutoFocus}>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{body}</DialogDescription>
        </DialogHeader>
        {failure && (
          <Banner tone="bad" data-testid={`${testId}.Failed`}>
            <span role="alert">{failure}</span>
          </Banner>
        )}
        <DialogFooter>
          <Button onClick={onClose} data-testid={`${testId}.Cancel`}>
            Cancel
          </Button>
          <Button variant="danger" disabled={busy} onClick={onConfirm} data-testid={confirmTestId}>
            {confirmLabel}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
