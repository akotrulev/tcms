import * as DialogPrimitive from '@radix-ui/react-dialog';
import type { ComponentProps } from 'react';

import { cn } from '../../lib/cn';

/**
 * A dialog held against the right edge: the screen it was opened from stays in view beside it. Focus,
 * Escape and the outside click are the dialog primitive's; on a narrow screen it is the whole width.
 */
const Sheet = DialogPrimitive.Root;

function SheetContent({ className, children, ...props }: ComponentProps<typeof DialogPrimitive.Content>) {
  return (
    <DialogPrimitive.Portal>
      <DialogPrimitive.Overlay className="fixed inset-0 z-50 bg-black/40" />
      <DialogPrimitive.Content
        className={cn(
          'fixed inset-y-0 right-0 z-50 flex w-full max-w-[560px] flex-col overflow-y-auto ' +
            'border-l border-line bg-raised shadow-e3 focus-visible:outline-none',
          className,
        )}
        {...props}
      >
        {children}
      </DialogPrimitive.Content>
    </DialogPrimitive.Portal>
  );
}

function SheetTitle({ className, ...props }: ComponentProps<typeof DialogPrimitive.Title>) {
  return (
    <DialogPrimitive.Title
      className={cn('m-0 text-[16px] leading-snug font-semibold text-ink', className)}
      {...props}
    />
  );
}

export { Sheet, SheetContent, SheetTitle };
