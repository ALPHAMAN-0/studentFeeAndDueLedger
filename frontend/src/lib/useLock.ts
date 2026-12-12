import { useRef } from 'react';

/** Synchronous guard against double submits (state updates are async, a ref is not). */
export function useLock() {
  const locked = useRef(false);
  return {
    /** Returns false when already locked. */
    acquire() {
      if (locked.current) return false;
      locked.current = true;
      return true;
    },
    release() {
      locked.current = false;
    },
  };
}
