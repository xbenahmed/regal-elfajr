import { DEFAULT_SETTINGS } from './local-store.service';
import { buildPushRequest, pushGovernorate } from './push-request';

const SUB: PushSubscriptionJSON = {
  endpoint: 'https://fcm.googleapis.com/fcm/send/abc',
  keys: { p256dh: 'P', auth: 'A' },
};

describe('buildPushRequest', () => {
  it('uses the saved governorate and the device time zone', () => {
    const req = buildPushRequest({ ...DEFAULT_SETTINGS, governorate: 'alexandria' }, SUB, 'Africa/Cairo')!;
    expect(req.governorate).toBe('alexandria');
    expect(req.timeZone).toBe('Africa/Cairo');
    expect(req.endpoint).toBe(SUB.endpoint);
    expect(req.keys).toEqual({ p256dh: 'P', auth: 'A' });
  });

  it('falls back to Cairo when no governorate is saved', () => {
    expect(buildPushRequest(DEFAULT_SETTINGS, SUB, 'Africa/Cairo')!.governorate).toBe('cairo');
  });

  it('picks the nearest governorate on the device for "my location" users', () => {
    const settings = { ...DEFAULT_SETTINGS, governorate: 'cairo', lat: 29.9792, lng: 31.1342 };
    expect(buildPushRequest(settings, SUB, 'Africa/Cairo')!.governorate).toBe('giza');
    expect(pushGovernorate(settings)).toEqual({ id: 'giza', fromLocation: true });
  });

  it('never carries lat, lng or the name', () => {
    const settings = { ...DEFAULT_SETTINGS, name: 'محمد', lat: 29.9792, lng: 31.1342 };
    const json = JSON.stringify(buildPushRequest(settings, SUB, 'Africa/Cairo'));
    for (const banned of ['lat', 'lng', 'name', 'محمد', '29.97']) {
      expect(json).not.toContain(banned);
    }
  });

  it('carries digits, reminders, azkar defaults and the Fajr-log switch', () => {
    const settings = {
      ...DEFAULT_SETTINGS,
      digits: 'latn' as const,
      pushReminders: { ...DEFAULT_SETTINGS.pushReminders, fajr: 15 as const },
      pushFajrLogReminder: true,
    };
    const req = buildPushRequest(settings, SUB, '')!;
    expect(req.digits).toBe('latn');
    expect(req.reminders).toEqual({ fajr: 15, dhuhr: 0, asr: 0, maghrib: 0, isha: 0 });
    expect(req.azkar).toEqual({ am: 30, pm: 30 });
    expect(req.fajrLogReminder).toBe(true);
    expect(req.timeZone).toBe('Africa/Cairo');
  });

  it('returns null for an incomplete subscription', () => {
    expect(buildPushRequest(DEFAULT_SETTINGS, { endpoint: SUB.endpoint }, 'Africa/Cairo')).toBeNull();
    expect(buildPushRequest(DEFAULT_SETTINGS, { keys: SUB.keys }, 'Africa/Cairo')).toBeNull();
  });
});
