import { describe, it, expect } from 'vitest';
import {
  formatDhakaDateTime,
  formatDhakaDate,
  todayInDhaka,
  nowInDhakaInput,
  localInputToDhakaOffset,
  formatTaka,
  formatCount,
} from './format';

describe('timezone is forced away from Dhaka in tests', () => {
  it('runs with a New York local timezone', () => {
    expect(Intl.DateTimeFormat().resolvedOptions().timeZone).toBe('America/New_York');
  });
});

describe('formatDhakaDateTime', () => {
  it('shows UTC instants in Bangladesh time', () => {
    // 04:30 UTC is 10:30 in Dhaka (UTC+6)
    expect(formatDhakaDateTime('2026-12-12T04:30:00Z')).toBe('12 Dec 2026, 10:30 am');
  });
  it('rolls over to the next Dhaka day after 18:00 UTC', () => {
    expect(formatDhakaDateTime('2026-12-12T18:30:00Z')).toBe('13 Dec 2026, 12:30 am');
  });
  it('returns a dash for empty values', () => {
    expect(formatDhakaDateTime(null)).toBe('-');
    expect(formatDhakaDateTime('')).toBe('-');
  });
});

describe('formatDhakaDate', () => {
  it('shows the Dhaka calendar date', () => {
    expect(formatDhakaDate('2026-12-12T20:00:00Z')).toBe('13 Dec 2026');
  });
});

describe('todayInDhaka', () => {
  it('is the Dhaka date even when New York is still on the previous day', () => {
    // 2026-12-12 19:00 UTC = 14:00 New York (12th) = 01:00 Dhaka (13th)
    expect(todayInDhaka(new Date('2026-12-12T19:00:00Z'))).toBe('2026-12-13');
  });
  it('around midnight Dhaka: 23:59 Dhaka is still the same day', () => {
    // 17:59 UTC = 23:59 Dhaka
    expect(todayInDhaka(new Date('2026-12-12T17:59:00Z'))).toBe('2026-12-12');
    expect(todayInDhaka(new Date('2026-12-12T18:00:00Z'))).toBe('2026-12-13');
  });
});

describe('nowInDhakaInput', () => {
  it('gives a datetime-local value in Dhaka time', () => {
    expect(nowInDhakaInput(new Date('2026-12-12T18:05:40Z'))).toBe('2026-12-13T00:05');
  });
});

describe('localInputToDhakaOffset', () => {
  it('appends seconds and the +06:00 offset', () => {
    expect(localInputToDhakaOffset('2026-12-12T10:30')).toBe('2026-12-12T10:30:00+06:00');
  });
  it('ignores seconds if the browser sends them', () => {
    expect(localInputToDhakaOffset('2026-12-12T10:30:45')).toBe('2026-12-12T10:30:00+06:00');
  });
  it('returns undefined for empty input', () => {
    expect(localInputToDhakaOffset('')).toBeUndefined();
  });
});

describe('formatTaka', () => {
  it('uses the taka sign and thousands grouping', () => {
    expect(formatTaka(12750)).toBe('৳12,750');
    expect(formatTaka(0)).toBe('৳0');
    expect(formatTaka(10000000)).toBe('৳10,000,000');
  });
});

describe('formatCount', () => {
  it('groups thousands so large counts are easy to read', () => {
    expect(formatCount(16833)).toBe('16,833');
    expect(formatCount(1)).toBe('1');
    expect(formatCount(0)).toBe('0');
  });
});
