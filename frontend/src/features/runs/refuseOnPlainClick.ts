import type { MouseEvent } from 'react';

/**
 * Stops a link to another case while marks are unsaved. A modified click opens a new tab and loses
 * nothing, so it passes.
 */
export function refuseOnPlainClick(event: MouseEvent, refuse: () => boolean): void {
  const plain = event.button === 0 && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey;
  if (plain && refuse()) event.preventDefault();
}
