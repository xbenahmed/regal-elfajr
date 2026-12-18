import { Injectable, computed, inject } from '@angular/core';
import umalquraTable from '../../../../shared/umalqura.json';
import { ClockService } from './clock.service';
import { DateKey, addDays, toDateKey } from './dates';
import { LocalStore } from './local-store.service';

export interface HijriDate {
  year: number;
  month: number; // 1…12
  day: number;
}

export interface HijriMonthRange {
  from: DateKey;
  to: DateKey;
  days: number;
}

export interface HijriTableMonth {
  hy: number;
  hm: number;
  from: DateKey;
  to: DateKey;
  days: number;
}

export const HIJRI_MIN_YEAR = umalquraTable.minYear;
export const HIJRI_MAX_YEAR = umalquraTable.maxYear;

export const HIJRI_MONTHS = [
  'محرم', 'صفر', 'ربيع الأول', 'ربيع الآخر', 'جمادى الأولى', 'جمادى الآخرة',
  'رجب', 'شعبان', 'رمضان', 'شوال', 'ذو القعدة', 'ذو الحجة',
] as const;

const MONTHS: readonly HijriTableMonth[] = umalquraTable.months.map(m => ({
  hy: m.hy,
  hm: m.hm,
  from: m.from,
  to: addDays(m.from, m.days - 1),
  days: m.days,
}));

export const UMALQURA_MONTHS: readonly HijriTableMonth[] = MONTHS;

function utcDayNumber(key: DateKey): number {
  const [y, m, d] = key.split('-').map(Number);
  return Math.floor(Date.UTC(y, m - 1, d) / 86_400_000);
}

function validateMonth(year: number, month: number): void {
  if (!Number.isInteger(year) || year < HIJRI_MIN_YEAR || year > HIJRI_MAX_YEAR) {
    throw new RangeError(`Hijri year must be between ${HIJRI_MIN_YEAR} and ${HIJRI_MAX_YEAR} (got ${year}).`);
  }
  if (!Number.isInteger(month) || month < 1 || month > 12) {
    throw new RangeError(`Hijri month must be between 1 and 12 (got ${month}).`);
  }
}

/** Hijri (Umm al-Qura) date of the local calendar day of `date`, shifted by the admin offset (−1/0/+1). */
export function hijriDate(date: Date, offset: number): HijriDate {
  const shifted = new Date(date.getFullYear(), date.getMonth(), date.getDate() + offset, 12);
  return hijriOfKey(toDateKey(shifted), 0);
}

export function hijriOfKey(key: DateKey, offset: number): HijriDate {
  const shifted = offset === 0 ? key : addDays(key, offset);
  const first = MONTHS[0].from;
  const last = MONTHS[MONTHS.length - 1].to;
  if (shifted < first || shifted > last) {
    throw new RangeError(
      `Date ${shifted} (from ${key} with offset ${offset}) is outside umalqura.json (${first}..${last}, ${HIJRI_MIN_YEAR}-${HIJRI_MAX_YEAR} AH).`,
    );
  }

  let lo = 0;
  let hi = MONTHS.length - 1;
  while (lo <= hi) {
    const mid = (lo + hi) >> 1;
    const entry = MONTHS[mid];
    if (shifted < entry.from) {
      hi = mid - 1;
    } else if (shifted > entry.to) {
      lo = mid + 1;
    } else {
      const day = utcDayNumber(shifted) - utcDayNumber(entry.from) + 1;
      return { year: entry.hy, month: entry.hm, day };
    }
  }

  throw new Error(`umalqura.json has a gap covering ${shifted}.`);
}

/** "6 رجب 1448 هـ" with Latin digits (pass it through the arDigits pipe). */
export function formatHijri(h: HijriDate): string {
  return `${h.day} ${HIJRI_MONTHS[h.month - 1]} ${h.year} هـ`;
}

export function shiftHijriMonth(year: number, month: number, by: number): { year: number; month: number } {
  validateMonth(year, month);
  const index = year * 12 + (month - 1) + by;
  const nextYear = Math.floor(index / 12);
  const nextMonth = (((index % 12) + 12) % 12) + 1;
  validateMonth(nextYear, nextMonth);
  return { year: nextYear, month: nextMonth };
}

/** First and last Gregorian day of a Hijri month, with the admin offset applied. */
export function hijriMonthRange(year: number, month: number, offset: number): HijriMonthRange {
  validateMonth(year, month);
  const entry = MONTHS[(year - HIJRI_MIN_YEAR) * 12 + (month - 1)];
  const from = offset === 0 ? entry.from : addDays(entry.from, -offset);
  return { from, to: addDays(from, entry.days - 1), days: entry.days };
}

/** Today's Hijri date as a signal, following the clock and the offset setting. */
@Injectable({ providedIn: 'root' })
export class HijriService {
  private readonly clock = inject(ClockService);
  private readonly store = inject(LocalStore);

  readonly offset = computed(() => this.store.settings().hijriOffset);
  readonly today = computed(() => hijriOfKey(this.clock.today(), this.offset()));

  of(key: DateKey): HijriDate {
    return hijriOfKey(key, this.offset());
  }

  monthRange(year: number, month: number): HijriMonthRange {
    return hijriMonthRange(year, month, this.offset());
  }
}
