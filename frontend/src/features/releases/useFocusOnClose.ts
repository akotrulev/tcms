import { useEffect, useRef } from 'react';

/** Closing an editor removes the control that had the focus: it goes back to the one that opened it. */
export function useFocusOnClose(open: boolean) {
  const opener = useRef<HTMLButtonElement>(null);
  const wasOpen = useRef(false);

  useEffect(() => {
    if (wasOpen.current && !open) opener.current?.focus();
    wasOpen.current = open;
  }, [open]);

  return opener;
}
