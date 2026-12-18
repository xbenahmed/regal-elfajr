import { HijriDate, shiftHijriMonth } from './hijri.service';
import type { MonthRef } from './models';

/** Canonical string key `YYYY-MM` for a Hijri month reference. */
export function monthKey(ref: MonthRef): string {
  return `${ref.hy}-${String(ref.hm).padStart(2, '0')}`;
}

/** Returns the current Hijri month and the immediately preceding one. */
export function currentAndPrevious(h: HijriDate): { current: MonthRef; previous: MonthRef } {
  const prev = shiftHijriMonth(h.year, h.month, -1);
  return {
    current: { hy: h.year, hm: h.month },
    previous: { hy: prev.year, hm: prev.month },
  };
}

/** Honor opens on the previous month during days 1–3 of a new Hijri month, otherwise the current month. */
export function defaultMonth(h: HijriDate): 'previous' | 'current' {
  return h.day <= 3 ? 'previous' : 'current';
}
