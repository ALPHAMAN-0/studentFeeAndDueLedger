import { describe, it, expect } from 'vitest';
import { renderHook } from '@testing-library/react';
import { useSubmissionKey } from './useSubmissionKey';

describe('useSubmissionKey', () => {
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
