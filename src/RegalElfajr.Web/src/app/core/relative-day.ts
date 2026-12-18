/**
 * Relative day label for a log or a group event (plan M3 Task 12).
 * `date` is a DateKey (`YYYY-MM-DD`) or an ISO timestamp; a timestamp is taken as its local calendar day.
 * Results: «النهارده» (today or later), «امبارح» (yesterday), «من يومين», «من 5 أيام», «من 12 يوم».
 */

import type { DateKey } from './dates';
import { daysLabel, fromDateKey, toDateKey } from './dates';

const MS_PER_DAY = 86_400_000;

/** Whole local days from `date` to `today`, described in Arabic. */
export function relativeDay(date: string, today: DateKey): string {
  const day = date.includes('T') ? toDateKey(new Date(date)) : date;
  // Both sides are local noon, so a DST jump is at most ±1 hour; rounding keeps the count exact.
  const n = Math.round((fromDateKey(today).getTime() - fromDateKey(day).getTime()) / MS_PER_DAY);

  if (n <= 0) {
    return 'النهارده';
  }
  if (n === 1) {
    return 'امبارح';
  }
  return `من ${daysLabel(n)}`;
}
