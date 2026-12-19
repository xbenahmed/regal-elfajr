import { DEFAULT_SETTINGS } from './local-store.service';
import { ProfileDto, Settings } from './models';
import { applyServerProfile, profileFromSettings } from './profile-sync';

const settings = (patch: Partial<Settings> = {}): Settings => ({
  ...DEFAULT_SETTINGS,
  name: 'أحمد',
  avatarKey: 'av2',
  governorate: 'alexandria',
  quranGoal: 7,
  showOnLeaderboard: true,
  profileUpdatedAt: '2026-12-16T10:00:00.000Z',
  ...patch,
});

const server = (patch: Partial<ProfileDto> = {}): ProfileDto => ({
  displayName: 'محمد',
  avatarKey: 'av4',
  governorate: 'giza',
  enabledHabits: ['fajr', 'quran'],
  quranGoal: 3,
  showOnLeaderboard: false,
  theme: 'light',
  updatedAt: '2026-12-16T11:00:00.000+00:00',
  ...patch,
});

describe('profileFromSettings', () => {
  it('sends the profile keys and the edit time', () => {
    const p = profileFromSettings(settings({ theme: 'dark', zikrSize: 24, onboardedAt: '2026-12-15T08:00:00.000Z' }));
    expect(p).toMatchObject({
      displayName: 'أحمد',
      avatarKey: 'av2',
      governorate: 'alexandria',
      quranGoal: 7,
      showOnLeaderboard: true,
      theme: 'dark',
      zikrSize: 24,
      onboardedAt: '2026-12-15T08:00:00.000Z',
    });
    expect(p.updatedAt).toBe('2026-12-16T10:00:00.000Z');
  });

  it('uses the nearest governorate in location mode and never sends coordinates', () => {
    const p = profileFromSettings(settings({ governorate: null, lat: 30.04, lng: 31.23 }));
    expect(p.governorate).toBe('cairo');
    expect(JSON.stringify(p)).not.toMatch(/lat|lng|30\.04/);
  });

  it('falls back to a default avatar and the current time when nothing was picked', () => {
    const p = profileFromSettings(settings({ avatarKey: null, profileUpdatedAt: null }));
    expect(p.avatarKey).toBe('av1');
    expect(Date.parse(p.updatedAt)).toBeGreaterThan(0);
  });
});

describe('applyServerProfile', () => {
  it('applies a newer server profile and clears the dirty flag', () => {
    const patch = applyServerProfile(
      settings({ profileDirty: true, onboardedAt: null }),
      server({ theme: 'dark', zikrSize: 28, onboardedAt: '2026-12-14T05:00:00.000+00:00' }),
    );
    expect(patch).toMatchObject({
      name: 'محمد',
      avatarKey: 'av4',
      governorate: 'giza',
      quranGoal: 3,
      showOnLeaderboard: false,
      theme: 'dark',
      zikrSize: 28,
      onboardedAt: '2026-12-14T05:00:00.000+00:00',
      profileDirty: false,
    });
    expect(patch?.profileUpdatedAt).toBe('2026-12-16T11:00:00.000+00:00');
  });

  it('ignores an older server profile', () => {
    expect(applyServerProfile(settings(), server({ updatedAt: '2026-12-16T09:00:00.000+00:00' }))).toBeNull();
  });

  it('ignores the same instant written differently', () => {
    expect(applyServerProfile(settings(), server({ updatedAt: '2026-12-16T10:00:00.000+00:00' }))).toBeNull();
  });

  it('applies when the device never synced a profile', () => {
    expect(applyServerProfile(settings({ profileUpdatedAt: null }), server())).not.toBeNull();
  });

  it('force applies even when the device looks newer (login: the account wins)', () => {
    expect(applyServerProfile(settings(), server({ updatedAt: '2026-12-16T09:00:00.000+00:00' }), true)).not.toBeNull();
  });

  it('keeps location mode: governorate stays null', () => {
    const patch = applyServerProfile(settings({ governorate: null, lat: 30.04, lng: 31.23 }), server());
    expect(patch?.governorate).toBeNull();
  });
});
