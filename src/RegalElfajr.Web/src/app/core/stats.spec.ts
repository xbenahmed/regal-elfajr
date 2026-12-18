import { DateKey, addDays } from './dates';
import { HabitKey } from './habits';
import { DailyLog } from './models';
import { currentStreak, indexLogs, longestStreak, monthStats, nextMilestone, pointsBetween } from './stats.service';

function log(date: DateKey, habitKey: HabitKey, value: number): DailyLog {
  return { date, habitKey, value, updatedAt: '2026-12-15T00:00:00.000Z', synced: 0 };
}

/** Fajr in the mosque on every day from `from`, `days` days long. */
function mosqueRun(from: DateKey, days: number): DailyLog[] {
  return Array.from({ length: days }, (_, i) => log(addDays(from, i), 'fajr', 2));
}

describe('stats', () => {
  const today = '2026-12-15';

  describe('currentStreak', () => {
    it('is 0 with no data', () => {
      expect(currentStreak(indexLogs([]), today)).toBe(0);
    });

    it('counts consecutive mosque days ending today', () => {
      expect(currentStreak(indexLogs(mosqueRun('2026-12-13', 3)), today)).toBe(3);
    });

    it('still counts a run ending yesterday while today is not logged yet', () => {
      expect(currentStreak(indexLogs(mosqueRun('2026-12-12', 3)), today)).toBe(3);
    });

    it('is 0 when today is logged at home or missed', () => {
      const logs = [...mosqueRun('2026-12-12', 3), log(today, 'fajr', 1)];
      expect(currentStreak(indexLogs(logs), today)).toBe(0);
      const missed = [...mosqueRun('2026-12-12', 3), log(today, 'fajr', 0)];
      expect(currentStreak(indexLogs(missed), today)).toBe(0);
    });

    it('stops at a missed day and at an unlogged gap', () => {
      const missedDay = [log('2026-12-11', 'fajr', 2), log('2026-12-12', 'fajr', 0), ...mosqueRun('2026-12-13', 3)];
      expect(currentStreak(indexLogs(missedDay), today)).toBe(3);
      const gap = [log('2026-12-11', 'fajr', 2), ...mosqueRun('2026-12-13', 3)];
      expect(currentStreak(indexLogs(gap), today)).toBe(3);
    });

    it('runs across a month boundary', () => {
      expect(currentStreak(indexLogs(mosqueRun('2026-11-28', 5)), '2026-12-02')).toBe(5);
    });

    it('is 0 when the last mosque day was two days ago', () => {
      expect(currentStreak(indexLogs(mosqueRun('2026-12-10', 4)), today)).toBe(0);
    });

    it('ignores the other habits', () => {
      expect(currentStreak(indexLogs([log(today, 'dhuhr', 2), log(today, 'quran', 5)]), today)).toBe(0);
    });
  });

  describe('longestStreak', () => {
    const logs = indexLogs([...mosqueRun('2026-11-01', 2), log('2026-11-03', 'fajr', 1), ...mosqueRun('2026-11-04', 4)]);

    it('finds the longest run in the whole history', () => {
      expect(longestStreak(logs)).toBe(4);
      expect(longestStreak(indexLogs([]))).toBe(0);
    });

    it('only counts days inside the range', () => {
      expect(longestStreak(logs, { from: '2026-11-01', to: '2026-11-05' })).toBe(2);
      expect(longestStreak(logs, { from: '2026-11-06', to: '2026-11-30' })).toBe(2);
    });
  });

  describe('pointsBetween (PRD §7 + 7-day bonus)', () => {
    it('adds the points of every habit', () => {
      const logs = indexLogs([
        log(today, 'fajr', 2), log(today, 'dhuhr', 2), log(today, 'asr', 1),
        log(today, 'quran', 5), log(today, 'azkar_am', 1),
      ]);
      expect(pointsBetween(logs, { from: today, to: today }, 5)).toBe(10 + 3 + 0 + 3 + 2);
    });

    it('adds +10 for every 7 consecutive mosque days', () => {
      expect(pointsBetween(indexLogs(mosqueRun('2026-12-01', 7)), { from: '2026-12-01', to: '2026-12-31' }, 5)).toBe(80);
      expect(pointsBetween(indexLogs(mosqueRun('2026-12-01', 14)), { from: '2026-12-01', to: '2026-12-31' }, 5)).toBe(160);
      expect(pointsBetween(indexLogs(mosqueRun('2026-12-01', 6)), { from: '2026-12-01', to: '2026-12-31' }, 5)).toBe(60);
    });

    it('gives the bonus on the day the 7th day falls, even if the run started before the range', () => {
      const logs = indexLogs(mosqueRun('2026-12-01', 7));
      expect(pointsBetween(logs, { from: '2026-12-05', to: '2026-12-10' }, 5)).toBe(3 * 10 + 10);
      expect(pointsBetween(logs, { from: '2026-12-01', to: '2026-12-06' }, 5)).toBe(60);
    });

    it('is 0 with no data', () => {
      expect(pointsBetween(indexLogs([]), { from: '2026-12-01', to: '2026-12-31' }, 5)).toBe(0);
    });

    it('awards fast_white points only on Hijri days 13, 14, and 15 respecting offset', () => {
      const logs = indexLogs([
        log('2026-12-21', 'fast_white', 1), // Rajab 12 at offset 0; Rajab 13 at +1
        log('2026-12-22', 'fast_white', 1), // Rajab 13 at offset 0
        log('2026-12-24', 'fast_white', 1), // Rajab 15 at offset 0; Rajab 16 at +1
        log('2026-12-25', 'fast_white', 1), // Rajab 16 at offset 0
      ]);
      expect(pointsBetween(logs, { from: '2026-12-10', to: '2027-01-08' }, 5, 0)).toBe(10);
      expect(pointsBetween(logs, { from: '2026-12-09', to: '2027-01-07' }, 5, 1)).toBe(10);
    });
  });

  describe('monthStats', () => {
    // Rajab 1448 starts on Thursday 2026-12-10; today (Tue 15th) is its 6th day.
    const rajab = { year: 1448, month: 7, from: '2026-12-10', to: '2027-01-08' };
    const logs = indexLogs([
      log('2026-12-10', 'fajr', 2), log('2026-12-11', 'fajr', 1), log('2026-12-12', 'fajr', 0),
      log('2026-12-13', 'fajr', 2), log('2026-12-14', 'fajr', 2),
      log('2026-12-14', 'fast_mon_thu', 1), log('2026-12-12', 'fast_mon_thu', 1),
      log('2026-12-10', 'azkar_am', 1), log('2026-12-11', 'azkar_am', 1),
      log('2026-12-10', 'quran', 5), log('2026-12-11', 'quran', 3),
    ]);
    const s = monthStats(logs, rajab, today, 5);

    it('counts the Fajr states over the days so far', () => {
      expect(s.counted).toBe(6);
      expect(s.fajr).toEqual({ mosque: 3, home: 1, missed: 1, none: 1 });
      expect(s.mosquePercent).toBe(50);
    });

    it('describes every day of the month for the calendar', () => {
      expect(s.days.length).toBe(30);
      expect(s.days[0]).toEqual({ date: '2026-12-10', hijriDay: 1, fajr: 'mosque' });
      expect(s.days[1].fajr).toBe('home');
      expect(s.days[2].fajr).toBe('missed');
      expect(s.days[5]).toEqual({ date: today, hijriDay: 6, fajr: 'none' });
      expect(s.days[6].fajr).toBe('future');
    });

    it('counts Monday/Thursday fasting only on Mondays and Thursdays', () => {
      expect(s.habits.fast_mon_thu).toEqual({ done: 1, total: 2 });
    });

    it('counts white days (13–15) only once they have come', () => {
      expect(s.habits.fast_white).toEqual({ done: 0, total: 0 });
      const later = monthStats(logs, rajab, '2026-12-23', 5);
      expect(later.habits.fast_white.total).toBe(2);
    });

    it('counts adhkar and the Quran goal per day', () => {
      expect(s.habits.azkar_am).toEqual({ done: 2, total: 6 });
      expect(s.habits.quran).toEqual({ done: 1, total: 6 });
    });

    it('adds the month points and the longest streak in the month', () => {
      expect(s.points).toBe(10 + 4 + 0 + 10 + 10 + 5 + 2 + 2 + 3);
      expect(s.longestStreak).toBe(2);
    });

    it('counts nothing in a month that has not started', () => {
      const future = monthStats(logs, rajab, '2026-12-01', 5);
      expect(future.counted).toBe(0);
      expect(future.mosquePercent).toBe(0);
      expect(future.days.every(d => d.fajr === 'future')).toBe(true);
    });

    it('counts every day of a past month', () => {
      expect(monthStats(logs, rajab, '2027-02-01', 5).counted).toBe(30);
    });
  });

  describe('nextMilestone (7 / 20 / 40)', () => {
    it('points at the next badge', () => {
      expect(nextMilestone(0)).toEqual({ target: 7, remaining: 7 });
      expect(nextMilestone(12)).toEqual({ target: 20, remaining: 8 });
      expect(nextMilestone(20)).toEqual({ target: 40, remaining: 20 });
      expect(nextMilestone(40)).toBeNull();
    });
  });
});
