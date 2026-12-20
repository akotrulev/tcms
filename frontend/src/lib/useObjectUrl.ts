import { useEffect, useState } from 'react';

/**
 * An object URL for fetched bytes, revoked when the bytes change or the owner unmounts.
 *
 * The type is the caller's, not the response's: a blob URL has this app's origin, so what the browser
 * may make of the bytes is decided here and only from the types the caller already allows.
 */
export function useObjectUrl(blob: Blob | undefined, type: string): string | null {
  const [url, setUrl] = useState<string | null>(null);

  useEffect(() => {
    if (!blob) return;
    const next = URL.createObjectURL(blob.slice(0, blob.size, type));
    setUrl(next);
    return () => {
      URL.revokeObjectURL(next);
      setUrl(null);
    };
  }, [blob, type]);

  return url;
}
