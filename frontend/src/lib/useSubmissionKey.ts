import { useCallback, useMemo, useRef } from 'react';

/**
 * One Idempotency-Key per form submission. getKey() keeps returning the same key
 * (so a retry after an error is the same submission); reset() after a success or
 * when the user edits the form.
 */
export function useSubmissionKey() {
  const ref = useRef<string | null>(null);
  const getKey = useCallback(() => {
    if (!ref.current) ref.current = newKey();
    return ref.current;
  }, []);
  const reset = useCallback(() => {
    ref.current = null;
  }, []);
  return useMemo(() => ({ getKey, reset }), [getKey, reset]);
}

/** A random (version 4) UUID. crypto.randomUUID exists only on secure origins (https, localhost), so a UI
 * opened over plain HTTP on a LAN address falls back to crypto.getRandomValues, which works everywhere. */
function newKey(): string {
  if (typeof crypto.randomUUID === 'function') return crypto.randomUUID();
  const b = crypto.getRandomValues(new Uint8Array(16));
  b[6] = ((b[6] ?? 0) & 0x0f) | 0x40;
  b[8] = ((b[8] ?? 0) & 0x3f) | 0x80;
  const h = Array.from(b, (x) => x.toString(16).padStart(2, '0')).join('');
  return `${h.slice(0, 8)}-${h.slice(8, 12)}-${h.slice(12, 16)}-${h.slice(16, 20)}-${h.slice(20)}`;
}
