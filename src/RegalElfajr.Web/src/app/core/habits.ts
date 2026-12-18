/**
 * Habits, log values and points. Mirrors PRD §7 and §8 (HabitKey values are shared with the API).
 * The +10 bonus for every 7 consecutive Fajr-in-the-mosque days is applied by StatsService, not here.
 */

export const HABIT_KEYS = [
  'fajr', 'dhuhr', 'asr', 'maghrib', 'isha',
  'quran', 'azkar_am', 'azkar_pm',
  'fast_mon_thu', 'fast_white', 'fast_ramadan',
] as const;

export type HabitKey = (typeof HABIT_KEYS)[number];

export const PRAYER_KEYS = ['fajr', 'dhuhr', 'asr', 'maghrib', 'isha'] as const;
export type PrayerKey = (typeof PRAYER_KEYS)[number];

/** Value of a prayer log. Checkbox habits use 0 | 1; the Quran habit stores the page count. */
export const PrayerValue = {
  Missed: 0,
  Home: 1,
  Mosque: 2,
} as const;
export type PrayerValue = (typeof PrayerValue)[keyof typeof PrayerValue];

export const PRAYER_LABELS: Record<PrayerKey, string> = {
  fajr: 'الفجر',
  dhuhr: 'الظهر',
  asr: 'العصر',
  maghrib: 'المغرب',
  isha: 'العشاء',
};

export function isPrayer(key: HabitKey): key is PrayerKey {
  return (PRAYER_KEYS as readonly HabitKey[]).includes(key);
}

/** PRD §7 points table. */
export const POINTS = {
  fajrMosque: 10,
  fajrHome: 4,
  otherPrayerMosque: 3,
  quranGoal: 3,
  azkar: 2,
  fast: 5,
  fajrStreakBonus: 10,
  fajrStreakBonusEvery: 7,
} as const;

export interface LogValue {
  habitKey: HabitKey;
  value: number;
}

/** Points for one day's log of one habit. `quranGoal` is the user's daily page target. */
export function pointsFor(log: LogValue, quranGoal: number): number {
  const { habitKey, value } = log;
  switch (habitKey) {
    case 'fajr':
      return value === PrayerValue.Mosque ? POINTS.fajrMosque : value === PrayerValue.Home ? POINTS.fajrHome : 0;
    case 'dhuhr':
    case 'asr':
    case 'maghrib':
    case 'isha':
      return value === PrayerValue.Mosque ? POINTS.otherPrayerMosque : 0;
    case 'quran':
      return quranGoal > 0 && value >= quranGoal ? POINTS.quranGoal : 0;
    case 'azkar_am':
    case 'azkar_pm':
      return value >= 1 ? POINTS.azkar : 0;
    case 'fast_mon_thu':
    case 'fast_white':
      return value >= 1 ? POINTS.fast : 0;
    case 'fast_ramadan':
      // Not in the PRD §7 points table. TODO(Mohamed): decide Ramadan fasting points (Ramadan mode is M5).
      return 0;
  }
}

/** The toggles on the onboarding screen. Fajr is always on; some toggles cover several habits. */
export const CHALLENGES = [
  { id: 'prayers', title: 'باقي الصلوات الخمس', hint: 'سجّل كل صلاة: مسجد أو بيت', habits: ['dhuhr', 'asr', 'maghrib', 'isha'] },
  { id: 'quran', title: 'وِرد القرآن', hint: 'بعدد الصفحات اللي تختارها', habits: ['quran'] },
  { id: 'azkar', title: 'أذكار الصباح والمساء', hint: 'مع عدّاد تسبيح بلمسة', habits: ['azkar_am', 'azkar_pm'] },
  { id: 'fast_mon_thu', title: 'صيام الاثنين والخميس', hint: 'بيظهر في يومه بس', habits: ['fast_mon_thu'] },
  { id: 'fast_white', title: 'الأيام البيض', hint: '١٣ و١٤ و١٥ من كل شهر هجري', habits: ['fast_white'] },
] as const satisfies readonly { id: string; title: string; hint: string; habits: readonly HabitKey[] }[];

export type ChallengeId = (typeof CHALLENGES)[number]['id'];

/** Challenges switched on by default during onboarding (as in the design). */
export const DEFAULT_CHALLENGES: readonly ChallengeId[] = ['prayers', 'quran', 'azkar', 'fast_mon_thu'];

export const DEFAULT_QURAN_GOAL = 5;

/** Expands the chosen challenges into habit keys, in HABIT_KEYS order, always with Fajr. */
export function habitsForChallenges(ids: readonly ChallengeId[]): HabitKey[] {
  const chosen = new Set<HabitKey>(['fajr']);
  for (const challenge of CHALLENGES) {
    if (ids.includes(challenge.id)) {
      challenge.habits.forEach(h => chosen.add(h));
    }
  }
  return HABIT_KEYS.filter(k => chosen.has(k));
}

/** Arabic count of Quran pages: «صفحة واحدة» · «صفحتين» · «5 صفحات» · «12 صفحة» (Latin digits; use the arDigits pipe). */
export function pagesLabel(n: number): string {
  if (n === 1) {
    return 'صفحة واحدة';
  }
  if (n === 2) {
    return 'صفحتين';
  }
  return n >= 3 && n <= 10 ? `${n} صفحات` : `${n} صفحة`;
}
