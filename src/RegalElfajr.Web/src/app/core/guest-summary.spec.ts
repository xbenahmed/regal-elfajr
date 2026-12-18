import type { DailyLog } from './models';
import { guestSummary } from './guest-summary';
import type { DateKey } from './dates';
import type { HabitKey } from './habits';

function log(date: DateKey, habitKey: HabitKey, value: number): DailyLog {
  return { date, habitKey, value, updatedAt: '2026-12-15T10:00:00.000Z', synced: 0 };
}

describe('guestSummary', () => {
  it('is all zeros for no logs', () => {
    expect(guestSummary([])).toEqual({ fajrMosqueDays: 0, quranPages: 0, azkarCount: 0, total: 0 });
  });

  it('counts Fajr at the mosque (value 2) as days, not home Fajr', () => {
    const logs = [
      log('2026-12-10', 'fajr', 2),
      log('2026-12-11', 'fajr', 1),
      log('2026-12-12', 'fajr', 2),
      log('2026-12-13', 'fajr', 0),
      log('2026-12-13', 'dhuhr', 2),
    ];
    expect(guestSummary(logs).fajrMosqueDays).toBe(2);
  });

  it('sums Quran pages', () => {
    const logs = [
      log('2026-12-10', 'quran', 5),
      log('2026-12-11', 'quran', 3),
      log('2026-12-12', 'quran', 0),
    ];
    expect(guestSummary(logs).quranPages).toBe(8);
  });

  it('counts a day once when morning or evening adhkar is done', () => {
    const logs = [
      log('2026-12-10', 'azkar_am', 1),
      log('2026-12-10', 'azkar_pm', 1),
      log('2026-12-11', 'azkar_pm', 1),
      log('2026-12-12', 'azkar_am', 0),
      log('2026-12-12', 'azkar_pm', 0),
    ];
    expect(guestSummary(logs).azkarCount).toBe(2);
  });

  it('total is the sum of the three counts', () => {
    const logs = [
      log('2026-12-10', 'fajr', 2),
      log('2026-12-10', 'quran', 4),
      log('2026-12-10', 'azkar_am', 1),
      log('2026-12-11', 'fajr', 2),
    ];
    expect(guestSummary(logs)).toEqual({ fajrMosqueDays: 2, quranPages: 4, azkarCount: 1, total: 7 });
  });
});
