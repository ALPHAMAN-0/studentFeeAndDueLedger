import { useCallback, useMemo, useRef } from 'react';

/**
 * One Idempotency-Key per form submission. getKey() keeps returning the same key
 * (so a retry after an error is the same submission); reset() after a success or
 * when the user edits the form.
 */
export function useSubmissionKey() {
  const ref = useRef<string | null>(null);
  const getKey = useCallback(() => {
    if (!ref.current) ref.current = crypto.randomUUID();
    return ref.current;
  }, []);
  const reset = useCallback(() => {
    ref.current = null;
  }, []);
  return useMemo(() => ({ getKey, reset }), [getKey, reset]);
}
