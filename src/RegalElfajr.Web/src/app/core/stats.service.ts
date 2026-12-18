import { Injectable, computed, inject } from '@angular/core';
import { ClockService } from './clock.service';
import { DateKey, addDays, dateKeysBetween, dayOfWeek } from './dates';
import { HABIT_KEYS, HabitKey, POINTS, PrayerValue, pointsFor } from './habits';
import { HijriService, hijriOfKey } from './hijri.service';
import { LocalStore } from './local-store.service';
import { DailyLog } from './models';

/**
 * Streaks, month statistics and points, computed on the device from the logs.
 * Rules (keep in sync with the server's PointsEngine (M4); vectors in tests/RegalElfajr.Tests/Fixtures/points-vectors.json):
 * - A streak is consecutive days with Fajr in the mosque (value 2). An unlogged day breaks it.
 * - The current streak ends today, or yesterday while today's Fajr is not logged yet.
 * - Bonus: +10 on every day that completes 7, 14, 21… consecutive mosque days; the run may start before the range.
 * - Monday/Thursday fasting only counts on Mondays and Thursdays.
 * - White-days fasting only counts on Hijri days 13, 14 and 15 (using the shared Hijri calendar + admin offset).
 */

/** date → habit → value */
export type LogIndex = ReadonlyMap<DateKey, Partial<Record<HabitKey, number>>>;

export interface DateRange {
  from: DateKey;
  to: DateKey;
}

export type FajrState = 'mosque' | 'home' | 'missed' | 'none' | 'future';

export interface DayStat {
  date: DateKey;
  hijriDay: number;
  fajr: FajrState;
}

export interface HabitTally {
  done: number;
  total: number;
}

export interface MonthStats {
  days: DayStat[];
  /** Days of the month up to today (the ones that could have been logged). */
  counted: number;
  fajr: Record<'mosque' | 'home' | 'missed' | 'none', number>;
  /** Fajr-in-the-mosque days as a whole percentage of `counted`. */
  mosquePercent: number;
  habits: Record<HabitKey, HabitTally>;
  points: number;
  longestStreak: number;
}

export interface HijriMonthSpan extends DateRange {
  year: number;
  month: number;
}

export const MILESTONES = [7, 20, 40] as const;

const MONDAY = 1;
const THURSDAY = 4;
const WHITE_DAYS = [13, 14, 15];
const RAMADAN = 9;

export function indexLogs(logs: readonly DailyLog[]): LogIndex {
  const index = new Map<DateKey, Partial<Record<HabitKey, number>>>();
  for (const l of logs) {
    const day = index.get(l.date) ?? {};
    day[l.habitKey] = l.value;
    index.set(l.date, day);
  }
  return index;
}

function fajrValue(index: LogIndex, date: DateKey): number | undefined {
  return index.get(date)?.fajr;
}

function isMosque(index: LogIndex, date: DateKey): boolean {
  return fajrValue(index, date) === PrayerValue.Mosque;
}

/** Length of the mosque run that ends on `date` (0 if that day is not a mosque day). */
export function runEndingAt(index: LogIndex, date: DateKey): number {
  let n = 0;
  for (let d = date; isMosque(index, d); d = addDays(d, -1)) {
    n++;
  }
  return n;
}

export function currentStreak(index: LogIndex, today: DateKey): number {
  if (fajrValue(index, today) !== undefined) {
    return runEndingAt(index, today);
  }
  return runEndingAt(index, addDays(today, -1));
}

/** Longest run of mosque days, inside `range` when given, else in the whole history. */
export function longestStreak(index: LogIndex, range?: DateRange): number {
  const days = [...index.keys()]
    .filter(d => isMosque(index, d) && (!range || (d >= range.from && d <= range.to)))
    .sort();
  let best = 0;
  let run = 0;
  let prev: DateKey | null = null;
  for (const d of days) {
    run = prev !== null && addDays(prev, 1) === d ? run + 1 : 1;
    best = Math.max(best, run);
    prev = d;
  }
  return best;
}

function countsOnDay(habit: HabitKey, date: DateKey, hijriOffset: number): boolean {
  if (habit === 'fast_mon_thu') {
    const dow = dayOfWeek(date);
    return dow === MONDAY || dow === THURSDAY;
  }
  if (habit === 'fast_white') {
    return WHITE_DAYS.includes(hijriOfKey(date, hijriOffset).day);
  }
  return true;
}

/** Points earned from `range.from` to `range.to`, including the 7-day Fajr bonus. */
export function pointsBetween(index: LogIndex, range: DateRange, quranGoal: number, hijriOffset = 0): number {
  let total = 0;
  // Run length per day, filled in date order so each day reuses the previous one (linear, not quadratic).
  const runs = new Map<DateKey, number>();
  const dates = [...index.keys()].filter(d => d >= range.from && d <= range.to).sort();
  for (const date of dates) {
    const day = index.get(date)!;
    for (const habitKey of Object.keys(day) as HabitKey[]) {
      if (countsOnDay(habitKey, date, hijriOffset)) {
        total += pointsFor({ habitKey, value: day[habitKey] ?? 0 }, quranGoal);
      }
    }
    if (day.fajr === PrayerValue.Mosque) {
      const yesterday = addDays(date, -1);
      const run = (runs.get(yesterday) ?? runEndingAt(index, yesterday)) + 1;
      runs.set(date, run);
      if (run % POINTS.fajrStreakBonusEvery === 0) {
        total += POINTS.fajrStreakBonus;
      }
    }
  }
  return total;
}

function fajrStateOf(value: number | undefined): Exclude<FajrState, 'future'> {
  switch (value) {
    case PrayerValue.Mosque:
      return 'mosque';
    case PrayerValue.Home:
      return 'home';
    case PrayerValue.Missed:
      return 'missed';
    default:
      return 'none';
  }
}

function isDone(habit: HabitKey, value: number | undefined, quranGoal: number): boolean {
  if (value === undefined) {
    return false;
  }
  return habit === 'quran' ? quranGoal > 0 && value >= quranGoal : value >= 1;
}

/** Everything the Progress screen shows for one Hijri month. */
export function monthStats(
  index: LogIndex,
  month: HijriMonthSpan,
  today: DateKey,
  quranGoal: number,
  hijriOffset = 0,
): MonthStats {
  const all = dateKeysBetween(month.from, month.to);
  const days: DayStat[] = all.map((date, i) => ({
    date,
    hijriDay: i + 1,
    fajr: date > today ? 'future' : fajrStateOf(fajrValue(index, date)),
  }));
  const past = days.filter(d => d.fajr !== 'future');

  const fajr = { mosque: 0, home: 0, missed: 0, none: 0 };
  for (const d of past) {
    fajr[d.fajr as keyof typeof fajr]++;
  }

  const habits = Object.fromEntries(HABIT_KEYS.map(k => [k, { done: 0, total: 0 }])) as Record<HabitKey, HabitTally>;
  for (const d of past) {
    const day = index.get(d.date);
    for (const habit of HABIT_KEYS) {
      const applies =
        habit === 'fast_mon_thu' ? countsOnDay(habit, d.date, hijriOffset)
        : habit === 'fast_white' ? WHITE_DAYS.includes(d.hijriDay)
        : habit === 'fast_ramadan' ? month.month === RAMADAN
        : true;
      if (applies) {
        habits[habit].total++;
        if (isDone(habit, day?.[habit], quranGoal)) {
          habits[habit].done++;
        }
      }
    }
  }

  const counted = past.length;
  const lastCounted = counted > 0 ? past[counted - 1].date : month.from;
  return {
    days,
    counted,
    fajr,
    mosquePercent: counted > 0 ? Math.round((fajr.mosque / counted) * 100) : 0,
    habits,
    points: counted > 0 ? pointsBetween(index, { from: month.from, to: lastCounted }, quranGoal, hijriOffset) : 0,
    longestStreak: counted > 0 ? longestStreak(index, { from: month.from, to: lastCounted }) : 0,
  };
}

/** The next badge (7, 20 or 40 days) and how many days are left, or null after the last one. */
export function nextMilestone(streak: number): { target: number; remaining: number } | null {
  const target = MILESTONES.find(m => m > streak);
  return target === undefined ? null : { target, remaining: target - streak };
}

/** Signals over every log on the device; recomputed after each write. */
@Injectable({ providedIn: 'root' })
export class StatsService {
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly hijri = inject(HijriService);

  private readonly logs = this.store.watchLogs(() => ({ from: '0000-01-01', to: '9999-12-31' }));
  /** False until the logs are first read from the device. */
  readonly ready = computed(() => this.logs() !== undefined);
  readonly index = computed(() => indexLogs(this.logs() ?? []));

  readonly currentStreak = computed(() => currentStreak(this.index(), this.clock.today()));
  readonly bestStreak = computed(() => longestStreak(this.index()));
  readonly nextMilestone = computed(() => nextMilestone(this.currentStreak()));

  longestStreak(range?: DateRange): number {
    return longestStreak(this.index(), range);
  }

  points(range: DateRange): number {
    return pointsBetween(this.index(), range, this.store.settings().quranGoal, this.hijri.offset());
  }

  /** Read inside a computed/template to stay reactive. */
  monthStats(hijriYear: number, hijriMonth: number): MonthStats {
    const range = this.hijri.monthRange(hijriYear, hijriMonth);
    return monthStats(
      this.index(),
      { year: hijriYear, month: hijriMonth, ...range },
      this.clock.today(),
      this.store.settings().quranGoal,
      this.hijri.offset(),
    );
  }
}
