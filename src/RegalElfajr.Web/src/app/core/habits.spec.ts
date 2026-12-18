import { HABIT_KEYS, POINTS, PrayerValue, habitsForChallenges, isPrayer, pagesLabel, pointsFor } from './habits';

describe('habits', () => {
  it('lists the 11 habit keys from the PRD', () => {
    expect(HABIT_KEYS).toEqual([
      'fajr', 'dhuhr', 'asr', 'maghrib', 'isha',
      'quran', 'azkar_am', 'azkar_pm',
      'fast_mon_thu', 'fast_white', 'fast_ramadan',
    ]);
  });

  it('knows which habits are prayers', () => {
    expect(isPrayer('fajr')).toBe(true);
    expect(isPrayer('isha')).toBe(true);
    expect(isPrayer('quran')).toBe(false);
    expect(isPrayer('azkar_am')).toBe(false);
  });

  describe('pointsFor (PRD §7)', () => {
    const goal = 5;

    it('scores Fajr: mosque 10, home 4, missed 0', () => {
      expect(pointsFor({ habitKey: 'fajr', value: PrayerValue.Mosque }, goal)).toBe(10);
      expect(pointsFor({ habitKey: 'fajr', value: PrayerValue.Home }, goal)).toBe(4);
      expect(pointsFor({ habitKey: 'fajr', value: PrayerValue.Missed }, goal)).toBe(0);
    });

    it('scores the other prayers only in the mosque: 3', () => {
      for (const key of ['dhuhr', 'asr', 'maghrib', 'isha'] as const) {
        expect(pointsFor({ habitKey: key, value: PrayerValue.Mosque }, goal)).toBe(3);
        expect(pointsFor({ habitKey: key, value: PrayerValue.Home }, goal)).toBe(0);
        expect(pointsFor({ habitKey: key, value: PrayerValue.Missed }, goal)).toBe(0);
      }
    });

    it('scores the Quran wird 3 only when the page goal is reached', () => {
      expect(pointsFor({ habitKey: 'quran', value: 4 }, goal)).toBe(0);
      expect(pointsFor({ habitKey: 'quran', value: 5 }, goal)).toBe(3);
      expect(pointsFor({ habitKey: 'quran', value: 12 }, goal)).toBe(3);
      expect(pointsFor({ habitKey: 'quran', value: 0 }, 0)).toBe(0);
    });

    it('scores each adhkar 2', () => {
      expect(pointsFor({ habitKey: 'azkar_am', value: 1 }, goal)).toBe(2);
      expect(pointsFor({ habitKey: 'azkar_pm', value: 1 }, goal)).toBe(2);
      expect(pointsFor({ habitKey: 'azkar_am', value: 0 }, goal)).toBe(0);
    });

    it('scores Monday/Thursday and white-days fasting 5', () => {
      expect(pointsFor({ habitKey: 'fast_mon_thu', value: 1 }, goal)).toBe(5);
      expect(pointsFor({ habitKey: 'fast_white', value: 1 }, goal)).toBe(5);
      expect(pointsFor({ habitKey: 'fast_mon_thu', value: 0 }, goal)).toBe(0);
    });

    it('scores Ramadan fasting 10', () => {
      expect(pointsFor({ habitKey: 'fast_ramadan', value: 1 }, goal)).toBe(10);
      expect(pointsFor({ habitKey: 'fast_ramadan', value: 0 }, goal)).toBe(0);
    });

    it('keeps the 7-day Fajr bonus as a constant for the stats service', () => {
      expect(POINTS.fajrStreakBonus).toBe(10);
      expect(POINTS.fajrStreakBonusEvery).toBe(7);
    });
  });

  describe('habitsForChallenges', () => {
    it('always includes Fajr and expands grouped challenges', () => {
      expect(habitsForChallenges(['prayers', 'azkar'])).toEqual([
        'fajr', 'dhuhr', 'asr', 'maghrib', 'isha', 'azkar_am', 'azkar_pm',
      ]);
      expect(habitsForChallenges([])).toEqual(['fajr']);
    });
  });
});

describe('pagesLabel', () => {
  it('uses the Arabic count forms', () => {
    expect(pagesLabel(1)).toBe('صفحة واحدة');
    expect(pagesLabel(2)).toBe('صفحتين');
    expect(pagesLabel(5)).toBe('5 صفحات');
    expect(pagesLabel(10)).toBe('10 صفحات');
    expect(pagesLabel(11)).toBe('11 صفحة');
  });
});
