const TZ = 'Asia/Dhaka';

const dateTimeFmt = new Intl.DateTimeFormat('en-GB', {
  timeZone: TZ,
  day: 'numeric',
  month: 'short',
  year: 'numeric',
  hour: 'numeric',
  minute: '2-digit',
  hour12: true,
});

const dateFmt = new Intl.DateTimeFormat('en-GB', {
  timeZone: TZ,
  day: 'numeric',
  month: 'short',
  year: 'numeric',
});

// en-CA gives numeric parts; we read the parts so the output never depends on locale layout.
const partsFmt = new Intl.DateTimeFormat('en-CA', {
  timeZone: TZ,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  hourCycle: 'h23',
});

function parts(date: Date) {
  const out: Record<string, string> = {};
  for (const p of partsFmt.formatToParts(date)) out[p.type] = p.value;
  return out;
}

export function formatDhakaDateTime(iso: string | null | undefined): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  return dateTimeFmt.format(d);
}

export function formatDhakaDate(iso: string | null | undefined): string {
  if (!iso) return '-';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '-';
  return dateFmt.format(d);
}

/** Today's calendar date in Bangladesh as YYYY-MM-DD. */
export function todayInDhaka(now: Date = new Date()): string {
  const p = parts(now);
  return `${p.year}-${p.month}-${p.day}`;
}

/** Current Bangladesh time as a datetime-local value (YYYY-MM-DDTHH:mm). */
export function nowInDhakaInput(now: Date = new Date()): string {
  const p = parts(now);
  return `${p.year}-${p.month}-${p.day}T${p.hour}:${p.minute}`;
}

/** Converts a datetime-local value (read as Bangladesh time) to YYYY-MM-DDTHH:mm:00+06:00. */
export function localInputToDhakaOffset(value: string): string | undefined {
  if (!value) return undefined;
  return `${value.slice(0, 16)}:00+06:00`;
}

export function formatTaka(amount: number): string {
  return `৳${new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 }).format(amount)}`;
}

/** A plain count with thousands grouping, e.g. 16,833. */
export function formatCount(n: number): string {
  return new Intl.NumberFormat('en-US', { maximumFractionDigits: 0 }).format(n);
}
