/**
 * The person's own model key, kept in their browser and nowhere else (AC1): in `sessionStorage`, or in
 * `localStorage` when they ask. Never put it in the query cache, a URL, an error or a report.
 *
 * Filed per user id, so the next person to sign in on this browser does not find it.
 */
import { useCallback, useSyncExternalStore } from 'react';
import { useCurrentUserId } from '../../auth/useAuth';
import type { AssistModel } from '../../api/types';

export type ModelVendor = AssistModel['provider'];

export interface ModelKey {
  key: string;
  provider: ModelVendor;
  model: string;
  /** True when it is kept on the device and not only for the tab. */
  remembered: boolean;
}

/** In order: `sk-` also begins the two before it. */
const PREFIXES: readonly (readonly [string, ModelVendor])[] = [
  ['sk-ant-', 'anthropic'],
  ['sk-or-', 'openrouter'],
  ['sk-', 'openai'],
  ['AIza', 'google'],
];

export function detectVendor(key: string): ModelVendor | null {
  const trimmed = key.trim();
  return PREFIXES.find(([prefix]) => trimmed.startsWith(prefix))?.[1] ?? null;
}

const nameOf = (userId: string | undefined) => `tcms.ai-key:${userId ?? ''}`;
const listeners = new Set<() => void>();

/** Storage throws in some private modes; the key then lasts as long as the page. */
const fallback = new Map<string, string>();

function readRaw(name: string): string | null {
  try {
    return sessionStorage.getItem(name) ?? localStorage.getItem(name) ?? fallback.get(name) ?? null;
  } catch {
    return fallback.get(name) ?? null;
  }
}

function drop(name: string): void {
  fallback.delete(name);
  for (const store of ['sessionStorage', 'localStorage'] as const) {
    try {
      window[store].removeItem(name);
    } catch {
      /* nothing was kept there */
    }
  }
}

export function saveModelKey(userId: string | undefined, value: ModelKey): void {
  const name = nameOf(userId);
  drop(name);
  const raw = JSON.stringify(value);
  try {
    window[value.remembered ? 'localStorage' : 'sessionStorage'].setItem(name, raw);
  } catch {
    fallback.set(name, raw);
  }
  listeners.forEach((listener) => listener());
}

export function forgetModelKey(userId: string | undefined): void {
  drop(nameOf(userId));
  listeners.forEach((listener) => listener());
}

function parse(raw: string | null): ModelKey | null {
  if (!raw) return null;
  try {
    const value = JSON.parse(raw) as ModelKey;
    return typeof value.key === 'string' && typeof value.model === 'string' ? value : null;
  } catch {
    return null;
  }
}

function subscribe(listener: () => void): () => void {
  listeners.add(listener);
  window.addEventListener('storage', listener);
  return () => {
    listeners.delete(listener);
    window.removeEventListener('storage', listener);
  };
}

export function useModelKey(): ModelKey | null {
  const userId = useCurrentUserId();
  const snapshot = useCallback(() => readRaw(nameOf(userId)), [userId]);
  return parse(useSyncExternalStore(subscribe, snapshot));
}
