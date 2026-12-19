import { pushGovernorate } from './push-request';
import { ProfileDto, Settings, SyncProfileUpdate } from './models';

/**
 * The profile as the server stores it. Location mode sends the nearest governorate id, never coordinates.
 * Device-only choices (digits, Hijri offset, push settings) are not part of it.
 */
export function profileFromSettings(s: Settings): SyncProfileUpdate {
  return {
    displayName: s.name,
    avatarKey: s.avatarKey ?? 'av1',
    governorate: pushGovernorate(s).id,
    enabledHabits: [...s.enabledHabits],
    quranGoal: s.quranGoal,
    showOnLeaderboard: s.showOnLeaderboard,
    allowEncouragement: s.allowEncouragement ?? true,
    theme: s.theme,
    zikrSize: s.zikrSize,
    onboardedAt: s.onboardedAt,
    updatedAt: s.profileUpdatedAt ?? new Date().toISOString(),
  };
}

/**
 * The settings patch for a server profile, or null when the device copy is as new or newer (last write wins).
 * `force` (sign-in) makes the account win. A device in location mode keeps `governorate: null`.
 */
export function applyServerProfile(s: Settings, p: ProfileDto, force = false): Partial<Settings> | null {
  const newer = s.profileUpdatedAt === null || Date.parse(p.updatedAt) > Date.parse(s.profileUpdatedAt);
  if (!newer && !force) {
    return null;
  }
  const locationMode = s.lat !== null && s.lng !== null;
  return {
    name: p.displayName,
    avatarKey: p.avatarKey,
    governorate: locationMode ? null : p.governorate,
    enabledHabits: [...p.enabledHabits],
    quranGoal: p.quranGoal,
    showOnLeaderboard: p.showOnLeaderboard,
    allowEncouragement: p.allowEncouragement ?? true,
    theme: p.theme ?? 'light',
    zikrSize: p.zikrSize ?? 21,
    ...(p.onboardedAt && !s.onboardedAt ? { onboardedAt: p.onboardedAt } : {}),
    profileUpdatedAt: p.updatedAt,
    profileDirty: false,
  };
}
