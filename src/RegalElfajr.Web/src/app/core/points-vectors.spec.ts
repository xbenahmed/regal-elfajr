import vectors from '../../../../../tests/RegalElfajr.Tests/Fixtures/points-vectors.json';
import { HabitKey, PrayerValue } from './habits';
import { DailyLog } from './models';
import { indexLogs, longestStreak, pointsBetween } from './stats.service';

describe('points-vectors parity fixture', () => {
  for (const c of vectors.cases) {
    it(`matches ${c.name}`, () => {
      const logs: DailyLog[] = c.logs.map(([date, habitKey, value]) => ({
        date: String(date),
        habitKey: habitKey as HabitKey,
        value: Number(value),
        updatedAt: '2026-12-15T12:00:00Z',
        synced: 1,
      }));
      const index = indexLogs(logs);
      const range = { from: c.from, to: c.to };

      let fajrMosqueDays = 0;
      for (const [date, day] of index.entries()) {
        if (date >= range.from && date <= range.to && day.fajr === PrayerValue.Mosque) {
          fajrMosqueDays++;
        }
      }

      expect(pointsBetween(index, range, c.quranGoal, c.hijriOffset)).toBe(c.expected.points);
      expect(longestStreak(index, range)).toBe(c.expected.longestStreak);
      expect(fajrMosqueDays).toBe(c.expected.fajrMosqueDays);
    });
  }
});
