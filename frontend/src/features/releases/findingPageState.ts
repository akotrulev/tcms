import { useState } from 'react';
import { ApiError } from '../../api/client';
import type { Attachment } from '../../api/types';

export const TEST_ID = 'Finding';

/** The drafts a save will add, and whether anything is still going up. */
export function useDrafts() {
  const [drafts, setDrafts] = useState<Attachment[]>([]);
  const [stepsBusy, setStepsBusy] = useState(false);
  const [actualBusy, setActualBusy] = useState(false);
  const [filesBusy, setFilesBusy] = useState(false);

  return {
    drafts,
    setDrafts,
    setStepsBusy,
    setActualBusy,
    setFilesBusy,
    busy: stepsBusy || actualBusy || filesBusy,
  };
}

export const fieldErrorsOf = (error: unknown) => (error instanceof ApiError ? error.fieldErrors : null);
