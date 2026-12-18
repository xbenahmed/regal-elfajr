import type { DailyLog } from './models';
import { PrayerValue } from './habits';

/** Totals shown on «حسابي» for a guest before they register (data stays on the device). */
export interface GuestSummary {
  /** Days with Fajr at the mosque. */
  fajrMosqueDays: number;
  /** Quran pages read, summed over all days. */
  quranPages: number;
  /** Days with morning or evening adhkar done (a day counts once). */
  azkarCount: number;
  /** fajrMosqueDays + quranPages + azkarCount. */
  total: number;
}

export function guestSummary(logs: readonly DailyLog[]): GuestSummary {
  const mosqueFajrDays = new Set<string>();
  const azkarDays = new Set<string>();
  let quranPages = 0;

  for (const log of logs) {
    switch (log.habitKey) {
      case 'fajr':
        if (log.value === PrayerValue.Mosque) {
          mosqueFajrDays.add(log.date);
        }
        break;
      case 'quran':
        quranPages += log.value;
        break;
      case 'azkar_am':
      case 'azkar_pm':
        if (log.value >= 1) {
          azkarDays.add(log.date);
        }
        break;
    }
  }

  const fajrMosqueDays = mosqueFajrDays.size;
  const azkarCount = azkarDays.size;
  return {
    fajrMosqueDays,
    quranPages,
    azkarCount,
    total: fajrMosqueDays + quranPages + azkarCount,
  };
}
