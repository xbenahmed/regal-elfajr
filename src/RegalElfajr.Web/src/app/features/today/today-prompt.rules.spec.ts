import { reminderPrefix, pushCardVisible } from './today-prompt.rules';

const DAY = 24 * 60 * 60 * 1000;
const now = new Date(2026, 11, 16, 10, 0);
const ago = (ms: number): string => new Date(now.getTime() - ms).toISOString();

describe('pushCardVisible', () => {
  it('is visible when reminders are off and the store is ready', () => {
    expect(pushCardVisible('off', true, null, null, now)).toBe(true);
  });

  it('is hidden in state off until the service worker and store are ready', () => {
    expect(pushCardVisible('off', false, null, null, now)).toBe(false);
  });

  it('is hidden when reminders are on', () => {
    expect(pushCardVisible('on', true, null, null, now)).toBe(false);
  });

  it('is hidden when the browser denied notifications', () => {
    expect(pushCardVisible('denied', true, null, null, now)).toBe(false);
  });

  it('is hidden when the browser does not support push', () => {
    expect(pushCardVisible('unsupported', true, null, null, now)).toBe(false);
  });

  it('is visible on iPhone before install, even while not ready', () => {
    expect(pushCardVisible('ios-install-first', false, null, null, now)).toBe(true);
  });

  it('is hidden for 7 days after a dismiss', () => {
    expect(pushCardVisible('off', true, ago(DAY), null, now)).toBe(false);
    expect(pushCardVisible('ios-install-first', true, ago(6 * DAY + 23 * 60 * 60 * 1000), null, now)).toBe(false);
  });

  it('comes back exactly 7 days after a dismiss', () => {
    expect(pushCardVisible('off', true, ago(7 * DAY), null, now)).toBe(true);
  });

  it('is hidden for 24 h after the server reported reminders unavailable', () => {
    expect(pushCardVisible('off', true, null, ago(60 * 60 * 1000), now)).toBe(false);
  });

  it('comes back 24 h after the server reported reminders unavailable', () => {
    expect(pushCardVisible('off', true, null, ago(DAY), now)).toBe(true);
  });

  it('stays hidden when the unavailable window is still open, even after a long-ago dismiss', () => {
    expect(pushCardVisible('off', true, ago(30 * DAY), ago(60 * 1000), now)).toBe(false);
  });

  it('stays hidden when the dismiss window is still open, even after an old unavailable', () => {
    expect(pushCardVisible('off', true, ago(DAY), ago(30 * DAY), now)).toBe(false);
  });
});

describe('reminderPrefix', () => {
  it('uses «ب» before a label that starts with a letter', () => {
    expect(reminderPrefix('نص ساعة')).toBe('ب');
  });

  it('uses «بـ» before a label that starts with a digit', () => {
    expect(reminderPrefix('5 دقايق')).toBe('بـ');
  });
});
