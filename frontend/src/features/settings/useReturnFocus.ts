import { useState } from 'react';

/**
 * `onCloseAutoFocus` for a dialog opened by state rather than by a `DialogTrigger`.
 *
 * Radix returns focus to its trigger and, with none, leaves it on `<body>`. This remembers what had
 * focus when the dialog first rendered and hands it back.
 */
export function useReturnFocus(): (event: Event) => void {
  const [opener] = useState(() => document.activeElement);
  return (event) => {
    event.preventDefault();
    if (opener instanceof HTMLElement) opener.focus();
  };
}
