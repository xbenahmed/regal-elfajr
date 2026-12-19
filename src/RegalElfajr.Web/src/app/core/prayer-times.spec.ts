import { GOVERNORATES, governorateById } from './governorates';
import { computeDayTimes, formatClock, nextEvent } from './prayer-times.service';

const CAIRO = { lat: 30.0444, lng: 31.2357 };
const day = new Date(2026, 11, 15, 12);
const inCairo = (d: Date) => formatClock(d, 'Africa/Cairo');

describe('prayer times (adhan, Egyptian General Authority of Survey, Shafi)', () => {
  it('matches the Cairo vector for 2026-12-15', () => {
    const t = computeDayTimes(day, CAIRO);
    expect(inCairo(t.fajr).text).toBe('5:11');
    expect(inCairo(t.sunrise).text).toBe('6:43');
    expect(inCairo(t.dhuhr).text).toBe('11:51');
    expect(inCairo(t.asr).text).toBe('2:38');
    expect(inCairo(t.maghrib).text).toBe('4:57');
    expect(inCairo(t.isha).text).toBe('6:20');
  });

  it('formats a 12-hour clock with ص / م', () => {
    const t = computeDayTimes(day, CAIRO);
    expect(inCairo(t.sunrise)).toEqual({ text: '6:43', period: 'ص' });
    expect(inCairo(t.asr)).toEqual({ text: '2:38', period: 'م' });
    expect(inCairo(t.dhuhr).period).toBe('ص');
    // Default time zone helper is Africa/Cairo, so omitting timeZone matches Cairo exactly.
    expect(formatClock(t.fajr)).toEqual(inCairo(t.fajr));
  });

  describe('nextEvent', () => {
    const today = computeDayTimes(day, CAIRO);
    const tomorrow = computeDayTimes(new Date(2026, 11, 16, 12), CAIRO);
    const yesterday = computeDayTimes(new Date(2026, 11, 14, 12), CAIRO);

    it('counts down to sunrise right after Fajr, with progress from Fajr', () => {
      const now = new Date(today.fajr.getTime() + 27 * 60_000);
      const n = nextEvent(now, yesterday, today, tomorrow);
      expect(n.next.key).toBe('sunrise');
      expect(n.current.key).toBe('fajr');
      // Fajr 05:11 → sunrise 06:43 is 92 minutes; 27 of them have passed, 65 remain.
      expect(n.hours).toBe(1);
      expect(n.minutes).toBe(5);
      expect(n.progress).toBeCloseTo(27 / 92, 2);
    });

    it('counts down to tomorrow’s Fajr after Isha', () => {
      const now = new Date(today.isha.getTime() + 60_000);
      const n = nextEvent(now, yesterday, today, tomorrow);
      expect(n.next.key).toBe('fajr');
      expect(n.next.at.getTime()).toBe(tomorrow.fajr.getTime());
      expect(n.current.key).toBe('isha');
    });

    it('counts down to today’s Fajr after midnight, starting from yesterday’s Isha', () => {
      const now = new Date(2026, 11, 15, 1, 0);
      const n = nextEvent(now, yesterday, today, tomorrow);
      expect(n.next.key).toBe('fajr');
      expect(n.next.at.getTime()).toBe(today.fajr.getTime());
      expect(n.current.at.getTime()).toBe(yesterday.isha.getTime());
      expect(n.progress).toBeGreaterThan(0);
      expect(n.progress).toBeLessThan(1);
    });
  });
});

describe('governorates', () => {
  it('has the 27 governorates with unique ids and coordinates inside Egypt', () => {
    expect(GOVERNORATES.length).toBe(27);
    expect(new Set(GOVERNORATES.map(g => g.id)).size).toBe(27);
    expect(new Set(GOVERNORATES.map(g => g.name)).size).toBe(27);
    for (const g of GOVERNORATES) {
      expect(g.lat).toBeGreaterThan(22);
      expect(g.lat).toBeLessThan(32);
      expect(g.lng).toBeGreaterThan(24.5);
      expect(g.lng).toBeLessThan(37);
    }
  });

  it('uses the Cairo test-vector coordinates for Cairo', () => {
    expect(governorateById('cairo')).toMatchObject({ name: 'القاهرة', lat: 30.0444, lng: 31.2357 });
    expect(governorateById('nowhere')).toBeUndefined();
  });
});
