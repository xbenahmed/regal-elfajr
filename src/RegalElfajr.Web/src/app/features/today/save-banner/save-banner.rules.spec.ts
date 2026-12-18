import { shouldShowSaveBanner } from './save-banner.rules';

/** Local time, so the calendar-day checks mean the same thing on every machine. */
function at(year: number, month: number, day: number, hour = 10, minute = 0): Date {
  return new Date(year, month - 1, day, hour, minute);
}

describe('shouldShowSaveBanner', () => {
  const opened = at(2026, 12, 15).toISOString();

  it('is hidden when the app has never recorded a first open', () => {
    expect(shouldShowSaveBanner(null, null, at(2026, 12, 20), false)).toBe(false);
  });

  it('is hidden on the first day', () => {
    expect(shouldShowSaveBanner(opened, null, at(2026, 12, 15, 22), false)).toBe(false);
  });

  it('is hidden on the second day', () => {
    expect(shouldShowSaveBanner(opened, null, at(2026, 12, 16, 9), false)).toBe(false);
  });

  it('is shown from the third calendar day', () => {
    expect(shouldShowSaveBanner(opened, null, at(2026, 12, 17, 0, 5), false)).toBe(true);
  });

  it('stays hidden for 72 h after a dismiss', () => {
    const dismissed = at(2026, 12, 17, 11).toISOString();
    expect(shouldShowSaveBanner(opened, dismissed, at(2026, 12, 17, 12), false)).toBe(false);
  });

  it('comes back once 3 days have passed since the dismiss', () => {
    const dismissed = at(2026, 12, 17, 11).toISOString();
    const threeDaysAndAMinuteLater = new Date(new Date(dismissed).getTime() + 3 * 24 * 60 * 60 * 1000 + 60_000);
    expect(shouldShowSaveBanner(opened, dismissed, threeDaysAndAMinuteLater, false)).toBe(true);
  });

  it('is hidden when the user already has an account, even after the 3rd day', () => {
    expect(shouldShowSaveBanner(opened, null, at(2026, 12, 20), true)).toBe(false);
  });
});
