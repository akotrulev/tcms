import { act, fireEvent } from '@testing-library/react'
import { vi } from 'vitest'
import { api } from '../api/client'
import type { Attachment } from '../api/types'

/** A `File` that claims a size, so that a test of the limit allocates nothing. */
export function aFile(name: string, type = 'image/png', size?: number): File {
  const file = new File(['bytes'], name, { type })
  if (size !== undefined) Object.defineProperty(file, 'size', { value: size })
  return file
}

/** A clipboard holding files. `userEvent` cannot build one: jsdom has no `DataTransfer`. */
export async function pasteFiles(target: Element, files: File[]): Promise<void> {
  await act(async () => {
    fireEvent.paste(target, { clipboardData: { files } })
  })
}

export async function dropFiles(target: Element, files: File[]): Promise<void> {
  await act(async () => {
    fireEvent.drop(target, { dataTransfer: { files, types: ['Files'] } })
  })
}

export interface HeldUpload {
  path: string
  file: File
  signal: AbortSignal
  progress: (fraction: number) => void
  stored: (attachment: Attachment) => void
  fail: (error: unknown) => void
}

/** `api.upload` held open, so a test says when each file lands, and how. */
export function holdUploads(): HeldUpload[] {
  const held: HeldUpload[] = []
  vi.spyOn(api, 'upload').mockImplementation(((
    path: string,
    form: FormData,
    options: { signal: AbortSignal; onProgress: (fraction: number) => void },
  ) =>
    new Promise<Attachment>((resolve, reject) => {
      options.signal.addEventListener('abort', () => reject(new DOMException('cancelled', 'AbortError')))
      held.push({
        path,
        file: form.get('file') as File,
        signal: options.signal,
        progress: options.onProgress,
        stored: resolve,
        fail: reject,
      })
    })) as never)
  return held
}
