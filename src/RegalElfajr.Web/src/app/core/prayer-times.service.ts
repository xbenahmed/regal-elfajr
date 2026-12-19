import { Injectable, computed, inject } from '@angular/core';
import { CalculationMethod, Coordinates, Madhab, PrayerTimes } from 'adhan';
import { ClockService } from './clock.service';
import { addDays, fromDateKey } from './dates';
import { DEFAULT_GOVERNORATE_ID, governorateById } from './governorates';
import { LocalStore } from './local-store.service';
import { Settings } from './models';
import { userTimeZone } from './time-zone';

export const DAY_EVENTS = ['fajr', 'sunrise', 'dhuhr', 'asr', 'maghrib', 'isha'] as const;
export type DayEventKey = (typeof DAY_EVENTS)[number];

export const DAY_EVENT_LABELS: Record<DayEventKey, string> = {
  fajr: 'الفجر',
  sunrise: 'الشروق',
  dhuhr: 'الظهر',
  asr: 'العصر',
  maghrib: 'المغرب',
  isha: 'العشاء',
};

export type DayTimes = Record<DayEventKey, Date>;

export interface LatLng {
  lat: number;
  lng: number;
}

export interface DayEvent {
  key: DayEventKey;
  at: Date;
}

export interface NextEvent {
  /** The last event that has started (the current period). */
  current: DayEvent;
  next: DayEvent;
  hours: number;
  minutes: number;
  /** 0…1, how much of the time from `current` to `next` has passed. */
  progress: number;
}

export interface ClockText {
  /** 12-hour time with Latin digits, e.g. "5:11"; the arDigits pipe localizes it. */
  text: string;
  period: 'ص' | 'م';
}

function params() {
  const p = CalculationMethod.Egyptian();
  p.madhab = Madhab.Shafi;
  return p;
}

/** Prayer times for the calendar day of `date` (its local year/month/day). Instants are absolute. */
export function computeDayTimes(date: Date, at: LatLng): DayTimes {
  const t = new PrayerTimes(new Coordinates(at.lat, at.lng), date, params());
  return { fajr: t.fajr, sunrise: t.sunrise, dhuhr: t.dhuhr, asr: t.asr, maghrib: t.maghrib, isha: t.isha };
}

/** Formats an instant as a 12-hour clock in `timeZone` (defaults to `userTimeZone()`). */
export function formatClock(date: Date, timeZone: string = userTimeZone()): ClockText {
  const parts = new Intl.DateTimeFormat('en-US', {
    hour: 'numeric',
    minute: '2-digit',
    hour12: true,
    timeZone,
  }).formatToParts(date);
  const get = (type: Intl.DateTimeFormatPartTypes) => parts.find(p => p.type === type)?.value ?? '';
  return { text: `${get('hour')}:${get('minute')}`, period: get('dayPeriod').toUpperCase() === 'AM' ? 'ص' : 'م' };
}

/** The next event after `now` and the period it ends, looking into yesterday and tomorrow as needed. */
export function nextEvent(now: Date, yesterday: DayTimes, today: DayTimes, tomorrow: DayTimes): NextEvent {
  const timeline: DayEvent[] = [
    { key: 'isha', at: yesterday.isha },
    ...DAY_EVENTS.map(key => ({ key, at: today[key] })),
    { key: 'fajr', at: tomorrow.fajr },
  ];
  const i = timeline.findIndex(e => e.at.getTime() > now.getTime());
  const nextIndex = i === -1 ? timeline.length - 1 : i;
  const next = timeline[nextIndex];
  const current = timeline[Math.max(nextIndex - 1, 0)];
  const remainingMs = Math.max(next.at.getTime() - now.getTime(), 0);
  const totalMinutes = Math.ceil(remainingMs / 60_000);
  const span = next.at.getTime() - current.at.getTime();
  const progress = span > 0 ? Math.min(Math.max((now.getTime() - current.at.getTime()) / span, 0), 1) : 0;
  return { current, next, hours: Math.floor(totalMinutes / 60), minutes: totalMinutes % 60, progress };
}

/** Coordinates from the settings: the user's location if given, else the governorate capital, else Cairo. */
export function coordinatesFor(s: Pick<Settings, 'lat' | 'lng' | 'governorate'>): LatLng {
  if (s.lat !== null && s.lng !== null) {
    return { lat: s.lat, lng: s.lng };
  }
  const g = governorateById(s.governorate) ?? governorateById(DEFAULT_GOVERNORATE_ID)!;
  return { lat: g.lat, lng: g.lng };
}

/** Today's prayer times and the countdown to the next one, all computed on the device. */
@Injectable({ providedIn: 'root' })
export class PrayerTimesService {
  private readonly clock = inject(ClockService);
  private readonly store = inject(LocalStore);

  readonly coordinates = computed(() => coordinatesFor(this.store.settings()), {
    equal: (a, b) => a.lat === b.lat && a.lng === b.lng,
  });

  private readonly days = computed(() => {
    const at = this.coordinates();
    const key = this.clock.today();
    return {
      yesterday: computeDayTimes(fromDateKey(addDays(key, -1)), at),
      today: computeDayTimes(fromDateKey(key), at),
      tomorrow: computeDayTimes(fromDateKey(addDays(key, 1)), at),
    };
  });

  /** Today's six times (Fajr, sunrise, the four other prayers). */
  readonly today = computed(() => this.days().today);

  readonly nextPrayer = computed(() => {
    const d = this.days();
    return nextEvent(this.clock.now(), d.yesterday, d.today, d.tomorrow);
  });

  /** The coming Fajr: today's if it has not started yet, else tomorrow's. */
  readonly nextFajr = computed(() => {
    const d = this.days();
    return this.clock.now().getTime() < d.today.fajr.getTime() ? d.today.fajr : d.tomorrow.fajr;
  });

  /** Remaining time to the next event, updated every 30 s. */
  readonly countdown = computed(() => {
    const n = this.nextPrayer();
    return { hours: n.hours, minutes: n.minutes, progress: n.progress };
  });
}
