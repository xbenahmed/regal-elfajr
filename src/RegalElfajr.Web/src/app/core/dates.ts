/**
 * Calendar-day keys. A log's date is the device's local calendar day as `YYYY-MM-DD`; never a JS Date.
 * Arithmetic goes through local noon so DST switches (Egypt jumps at midnight) never shift the day.
 */

import { userTimeZone } from './time-zone';

export type DateKey = string;

const DATE_KEY = /^(\d{4})-(\d{2})-(\d{2})$/;

function pad(n: number): string {
  return n < 10 ? `0${n}` : String(n);
}

export function toDateKey(date: Date): DateKey {
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

/** Calendar day (`YYYY-MM-DD`) of `instant` in the given IANA time zone (defaults to `userTimeZone()`). */
export function dateKeyInZone(instant: Date, timeZone: string = userTimeZone()): DateKey {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone,
    year: 'numeric',
    month: '2-digit',
    day: '2-digit',
  }).formatToParts(instant);
  const get = (type: Intl.DateTimeFormatPartTypes) => parts.find(p => p.type === type)?.value ?? '';
  return `${get('year')}-${get('month')}-${get('day')}`;
}

export function isDateKey(value: string): boolean {
  return DATE_KEY.test(value);
}

/** Local noon of that day. */
export function fromDateKey(key: DateKey): Date {
  const m = DATE_KEY.exec(key);
  if (!m) {
    throw new Error(`Not a date key: ${key}`);
  }
  return new Date(Number(m[1]), Number(m[2]) - 1, Number(m[3]), 12);
}

export function todayKey(now: Date = new Date()): DateKey {
  return toDateKey(now);
}

export function addDays(key: DateKey, days: number): DateKey {
  const d = fromDateKey(key);
  d.setDate(d.getDate() + days);
  return toDateKey(d);
}

/** 0 = Sunday … 6 = Saturday. */
export function dayOfWeek(key: DateKey): number {
  return fromDateKey(key).getDay();
}

/** Every day from `from` to `to`, inclusive. Empty when `to` is before `from`. */
export function dateKeysBetween(from: DateKey, to: DateKey): DateKey[] {
  const keys: DateKey[] = [];
  for (let k = from; k <= to; k = addDays(k, 1)) {
    keys.push(k);
  }
  return keys;
}

/** PRD §7: a user may log today and yesterday only. */
export function canLogDate(date: DateKey, today: DateKey): boolean {
  return isDateKey(date) && (date === today || date === addDays(today, -1));
}

export const WEEKDAYS_AR = ['الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة', 'السبت'] as const;

export const GREGORIAN_MONTHS_AR = [
  'يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو',
  'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر',
] as const;

/** "15 ديسمبر" with Latin digits (pass it through the arDigits pipe). */
export function formatGregorianShort(key: DateKey): string {
  const d = fromDateKey(key);
  return `${d.getDate()} ${GREGORIAN_MONTHS_AR[d.getMonth()]}`;
}

export function weekdayName(key: DateKey): string {
  return WEEKDAYS_AR[dayOfWeek(key)];
}

/** Arabic count of days: «يوم واحد» · «يومين» · «5 أيام» · «12 يوم» (Latin digits; use the arDigits pipe). */
export function daysLabel(n: number): string {
  if (n === 1) {
    return 'يوم واحد';
  }
  if (n === 2) {
    return 'يومين';
  }
  return n >= 3 && n <= 10 ? `${n} أيام` : `${n} يوم`;
}
