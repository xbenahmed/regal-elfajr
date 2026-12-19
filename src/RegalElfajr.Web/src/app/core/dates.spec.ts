import { addDays, canLogDate, dateKeyInZone, dateKeysBetween, dayOfWeek, daysLabel, formatGregorianShort, fromDateKey, toDateKey, weekdayName } from './dates';

describe('dates', () => {
  it('turns a local Date into YYYY-MM-DD and back', () => {
    expect(toDateKey(new Date(2026, 11, 15, 23, 59))).toBe('2026-12-15');
    expect(toDateKey(new Date(2026, 0, 5, 0, 1))).toBe('2026-01-05');
    const d = fromDateKey('2026-12-15');
    expect([d.getFullYear(), d.getMonth(), d.getDate()]).toEqual([2026, 11, 15]);
  });

  it('adds days across month and year boundaries', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2026-03-01', -1)).toBe('2026-02-28');
    expect(addDays('2024-03-01', -1)).toBe('2024-02-29');
    expect(addDays('2026-12-15', 0)).toBe('2026-12-15');
  });

  it('adds days across the Egyptian DST switch (midnight does not exist that night)', () => {
    expect(addDays('2026-04-23', 1)).toBe('2026-04-24');
    expect(addDays('2026-04-24', 1)).toBe('2026-04-25');
  });

  it('gives the weekday, Sunday = 0', () => {
    expect(dayOfWeek('2026-12-15')).toBe(2); // Tuesday
    expect(dayOfWeek('2026-12-17')).toBe(4); // Thursday
  });

  it('lists every day of a range, inclusive', () => {
    expect(dateKeysBetween('2026-12-30', '2027-01-02')).toEqual([
      '2026-12-30', '2026-12-31', '2027-01-01', '2027-01-02',
    ]);
    expect(dateKeysBetween('2026-12-15', '2026-12-14')).toEqual([]);
  });

  describe('canLogDate (PRD §7: only today and yesterday)', () => {
    const today = '2026-12-15';

    it('allows today and yesterday', () => {
      expect(canLogDate('2026-12-15', today)).toBe(true);
      expect(canLogDate('2026-12-14', today)).toBe(true);
    });

    it('refuses older days and future days', () => {
      expect(canLogDate('2026-12-13', today)).toBe(false);
      expect(canLogDate('2026-12-16', today)).toBe(false);
      expect(canLogDate('2025-12-15', today)).toBe(false);
    });

    it('allows yesterday across a month boundary', () => {
      expect(canLogDate('2026-11-30', '2026-12-01')).toBe(true);
    });

    it('refuses malformed keys', () => {
      expect(canLogDate('15-12-2026', today)).toBe(false);
      expect(canLogDate('', today)).toBe(false);
    });
  });
});

describe('Arabic date names', () => {
  it('names the weekday and the Gregorian month', () => {
    expect(weekdayName('2026-12-15')).toBe('الثلاثاء');
    expect(formatGregorianShort('2026-12-15')).toBe('15 ديسمبر');
  });
});

describe('daysLabel', () => {
  it('uses the Arabic count forms', () => {
    expect(daysLabel(0)).toBe('0 يوم');
    expect(daysLabel(1)).toBe('يوم واحد');
    expect(daysLabel(2)).toBe('يومين');
    expect(daysLabel(8)).toBe('8 أيام');
    expect(daysLabel(13)).toBe('13 يوم');
  });
});

describe('dateKeyInZone', () => {
  it('computes the calendar day in Africa/Cairo regardless of UTC or New York date', () => {
    // 2026-12-18 22:30 UTC == 2026-12-19 00:30 Cairo == 2026-12-18 17:30 New York
    const instant = new Date('2026-12-18T22:30:00Z');
    expect(dateKeyInZone(instant, 'Africa/Cairo')).toBe('2026-12-19');
    expect(dateKeyInZone(instant, 'UTC')).toBe('2026-12-18');
    expect(dateKeyInZone(instant, 'America/New_York')).toBe('2026-12-18');
  });
});
