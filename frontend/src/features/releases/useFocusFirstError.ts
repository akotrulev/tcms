import { useEffect, useRef } from 'react';

/** A save that was refused over a field puts the focus on the first one marked invalid. */
export function useFocusFirstError(titleMissing: boolean, refusal: unknown) {
  const form = useRef<HTMLFormElement>(null);

  useEffect(() => {
    if (titleMissing || refusal) {
      form.current?.querySelector<HTMLElement>('[aria-invalid="true"]')?.focus();
    }
  }, [titleMissing, refusal]);

  return form;
}
