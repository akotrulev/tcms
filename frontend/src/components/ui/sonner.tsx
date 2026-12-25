import { Toaster as SonnerToaster, type ToasterProps } from 'sonner';

/**
 * Below `sm` a toast sits above the phone's bottom bar wherever one is drawn (`data-bottom-bar`, 051).
 * The toaster is mounted outside the router, so the page tells it, through CSS. `!` because sonner
 * sets the same property on the element itself.
 */
const ABOVE_THE_BOTTOM_BAR =
  'max-sm:[body:has([data-bottom-bar])_&]:[--mobile-offset-bottom:calc(3.5rem+9px+env(safe-area-inset-bottom))]!';

/**
 * The runner's result bar is fixed to the bottom of a phone too, with no bottom bar under it. Its
 * height changes with what it says, so it publishes `--result-bar-height`; 16rem until it has.
 */
const ABOVE_THE_RESULT_BAR =
  'max-sm:[body:has([data-result-bar])_&]:[--mobile-offset-bottom:calc(var(--result-bar-height,16rem)+9px)]!';

function Toaster(props: ToasterProps) {
  return (
    <SonnerToaster
      className={`toaster group ${ABOVE_THE_BOTTOM_BAR} ${ABOVE_THE_RESULT_BAR}`}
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
