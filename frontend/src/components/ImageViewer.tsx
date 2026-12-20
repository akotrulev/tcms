/** A picture at its own size, over the page. The thumbnail given as `children` is what opens it. */
import type { ReactNode } from 'react';
import {
  Button,
  Dialog,
  DialogClose,
  DialogContent,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from './ui';

export function ImageViewer({
  src,
  name,
  children,
}: {
  /** An object URL of bytes already read — never an API address, which carries no credential. */
  src: string;
  name: string;
  children: ReactNode;
}) {
  return (
    <Dialog>
      <DialogTrigger asChild>
        <button
          type="button"
          aria-label={`Open ${name} full size`}
          className="flex size-full cursor-zoom-in items-center justify-center border-0 bg-transparent p-0 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-[color:var(--color-given)]"
        >
          {children}
        </button>
      </DialogTrigger>
      <DialogContent
        data-testid="Image.FullSize"
        aria-describedby={undefined}
        className="w-auto max-w-[95vw] min-w-[min(24rem,95vw)] p-4"
      >
        <DialogHeader>
          <DialogTitle className="break-all">{name}</DialogTitle>
        </DialogHeader>
        {/* Focusable, so a keyboard can scroll a picture larger than the screen. */}
        <div
          tabIndex={0}
          role="region"
          aria-label={`${name}, full size`}
          className="mt-3 max-h-[75vh] overflow-auto focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-[color:var(--color-given)]"
        >
          <img src={src} alt={name} className="max-w-none" />
        </div>
        <DialogFooter className="mt-3">
          <DialogClose asChild>
            <Button variant="quiet" data-testid="Image.FullSize.Close">
              Close
            </Button>
          </DialogClose>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
