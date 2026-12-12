import { describe, it, expect, vi, afterEach } from 'vitest';
import { renderHook } from '@testing-library/react';
import { useSubmissionKey } from './useSubmissionKey';

describe('useSubmissionKey', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('still makes a UUID where crypto.randomUUID is missing (plain HTTP on a LAN address)', () => {
    const real = globalThis.crypto;
    vi.stubGlobal('crypto', { getRandomValues: real.getRandomValues.bind(real) });
    const { result } = renderHook(() => useSubmissionKey());
    const key = result.current.getKey();
    expect(key).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    result.current.reset();
    expect(result.current.getKey()).not.toBe(key);
  });

  it('returns the same key until reset', () => {
    const { result } = renderHook(() => useSubmissionKey());
    const a = result.current.getKey();
    expect(a).toMatch(/^[0-9a-f-]{36}$/);
    expect(result.current.getKey()).toBe(a);
    result.current.reset();
    const b = result.current.getKey();
    expect(b).not.toBe(a);
    expect(result.current.getKey()).toBe(b);
  });
});
