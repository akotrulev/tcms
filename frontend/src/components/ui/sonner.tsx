import { Toaster as SonnerToaster, type ToasterProps } from 'sonner';

/**
 * Below `sm` a toast sits above the phone's bottom bar wherever one is drawn (`data-bottom-bar`, 051).
 * The toaster is mounted outside the router, so the page tells it, through CSS. `!` because sonner
 * sets the same property on the element itself.
 */
const ABOVE_THE_BOTTOM_BAR =
  'max-sm:[body:has([data-bottom-bar])_&]:[--mobile-offset-bottom:calc(3.5rem+9px+env(safe-area-inset-bottom))]!';

function Toaster(props: ToasterProps) {
  return (
    <SonnerToaster
      className={`toaster group ${ABOVE_THE_BOTTOM_BAR}`}
      toastOptions={{
        classNames: {
          toast:
            'group toast bg-panel! text-ink! border! border-line! shadow-e3!',
          description: 'text-ink-3!',
          actionButton: 'bg-steel! text-[color:var(--color-on-action)]!',
          cancelButton: 'bg-wash-3! text-ink-2!',
        },
      }}
      {...props}
    />
  );
}

export { Toaster };
