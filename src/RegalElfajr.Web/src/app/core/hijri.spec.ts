import vectors from '../../../../../tests/RegalElfajr.Tests/Fixtures/hijri-vectors.json';
import { addDays } from './dates';
import { toArabicDigits } from './digits';
import {
  HIJRI_MAX_YEAR,
  HIJRI_MIN_YEAR,
  UMALQURA_MONTHS,
  formatHijri,
  hijriDate,
  hijriMonthRange,
  hijriOfKey,
  shiftHijriMonth,
} from './hijri.service';

describe('hijri (shared umalqura.json + admin offset)', () => {
  const dec15 = new Date(2026, 11, 15, 12);

  it('validates umalqura.json covers 1440-1500 AH with 29/30-day months and zero gaps', () => {
    expect(HIJRI_MIN_YEAR).toBe(1440);
    expect(HIJRI_MAX_YEAR).toBe(1500);
    expect(UMALQURA_MONTHS.length).toBe((1500 - 1440 + 1) * 12);

    UMALQURA_MONTHS.forEach((m, i) => {
      expect(m.hy).toBe(1440 + Math.floor(i / 12));
      expect(m.hm).toBe((i % 12) + 1);
      expect(m.days === 29 || m.days === 30).toBe(true);
      expect(m.to).toBe(addDays(m.from, m.days - 1));
      if (i > 0) {
        expect(m.from).toBe(addDays(UMALQURA_MONTHS[i - 1].to, 1));
      }
    });
  });

  it('matches every date and month-range case in shared hijri-vectors.json', () => {
    for (const v of vectors.dates) {
      expect(hijriOfKey(v.date, v.offset)).toEqual({ year: v.hy, month: v.hm, day: v.hd });
    }
    for (const r of vectors.monthRanges) {
      expect(hijriMonthRange(r.hy, r.hm, r.offset)).toEqual({ from: r.from, to: r.to, days: r.days });
    }
  });

  it('gives 6 Rajab 1448 for 2026-12-15', () => {
    expect(hijriDate(dec15, 0)).toEqual({ year: 1448, month: 7, day: 6 });
    expect(toArabicDigits(formatHijri(hijriDate(dec15, 0)))).toBe('٦ رجب ١٤٤٨ هـ');
  });

  it('applies the admin offset of ±1 day', () => {
    expect(hijriDate(dec15, 1)).toEqual({ year: 1448, month: 7, day: 7 });
    expect(hijriDate(dec15, -1)).toEqual({ year: 1448, month: 7, day: 5 });
  });

  it('finds the Gregorian range of Rajab 1448', () => {
    const r = hijriMonthRange(1448, 7, 0);
    expect(r.from).toBe('2026-12-10');
    expect(hijriDate(new Date(2026, 11, 9, 12), 0).month).toBe(6);
    expect(r.days).toBeGreaterThanOrEqual(29);
    expect(r.days).toBeLessThanOrEqual(30);
  });

  it('moves the range when the offset is set', () => {
    expect(hijriMonthRange(1448, 7, 1).from).toBe('2026-12-09');
    expect(hijriMonthRange(1448, 7, -1).from).toBe('2026-12-11');
  });

  it('makes consecutive months touch without gaps (across a Hijri year boundary too)', () => {
    for (const [y, m] of [[1448, 7], [1447, 12], [1448, 1]] as const) {
      const a = hijriMonthRange(y, m, 0);
      const next = shiftHijriMonth(y, m, 1);
      const b = hijriMonthRange(next.year, next.month, 0);
      expect(b.from).toBe(addDays(a.to, 1));
    }
  });

  it('steps months across the year boundary', () => {
    expect(shiftHijriMonth(1448, 12, 1)).toEqual({ year: 1449, month: 1 });
    expect(shiftHijriMonth(1448, 1, -1)).toEqual({ year: 1447, month: 12 });
    expect(shiftHijriMonth(1448, 7, -2)).toEqual({ year: 1448, month: 5 });
  });

  it('throws RangeError outside 1440-1500 AH instead of falling back', () => {
    expect(() => hijriMonthRange(1439, 12, 0)).toThrow(RangeError);
    expect(() => hijriMonthRange(1501, 1, 0)).toThrow(RangeError);
    expect(() => hijriOfKey('2018-09-10', 0)).toThrow(RangeError);
    expect(() => hijriOfKey('2077-11-17', 0)).toThrow(RangeError);
  });
});

describe('digits', () => {
  it('converts Latin digits to Arabic-Indic and leaves the rest', () => {
    expect(toArabicDigits('5:11 ص · 2026')).toBe('٥:١١ ص · ٢٠٢٦');
  });
});
