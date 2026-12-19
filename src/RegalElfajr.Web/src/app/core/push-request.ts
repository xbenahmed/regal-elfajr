import { DEFAULT_GOVERNORATE_ID, governorateById, nearestGovernorate } from './governorates';
import { PushSubscriptionRequest, Settings } from './models';

export const DEFAULT_TIME_ZONE = 'Africa/Cairo';

type PushSettings = Pick<
  Settings,
  'governorate' | 'lat' | 'lng' | 'digits' | 'pushReminders' | 'pushAzkarReminders' | 'pushFajrLogReminder'
>;

/**
 * The governorate the server will use. A "my location" user keeps `governorate = null` on the device, so the device
 * picks the nearest governorate itself: the server never sees coordinates.
 */
export function pushGovernorate(settings: Pick<Settings, 'governorate' | 'lat' | 'lng'>): { id: string; fromLocation: boolean } {
  if (settings.lat !== null && settings.lng !== null) {
    return { id: nearestGovernorate(settings.lat, settings.lng).id, fromLocation: true };
  }
  const id = governorateById(settings.governorate)?.id ?? DEFAULT_GOVERNORATE_ID;
  return { id, fromLocation: false };
}

export function deviceTimeZone(): string {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || DEFAULT_TIME_ZONE;
  } catch {
    return DEFAULT_TIME_ZONE;
  }
}

/** Builds the anonymous registration. Returns null when the browser subscription has no endpoint or keys. */
export function buildPushRequest(
  settings: PushSettings,
  subscription: PushSubscriptionJSON,
  timeZone: string,
): PushSubscriptionRequest | null {
  const { endpoint, keys } = subscription;
  if (!endpoint || !keys?.['p256dh'] || !keys['auth']) {
    return null;
  }
  return {
    endpoint,
    keys: { p256dh: keys['p256dh'], auth: keys['auth'] },
    governorate: pushGovernorate(settings).id,
    timeZone: timeZone || DEFAULT_TIME_ZONE,
    digits: settings.digits,
    reminders: { ...settings.pushReminders },
    fajrLogReminder: settings.pushFajrLogReminder,
    azkar: { ...(settings.pushAzkarReminders ?? { am: null, pm: null }) },
  };
}
