import { AVATAR_KEYS, AvatarKey, avatarBackground } from '../../../core/avatars';

/** Whole percent of `whole`; 0 when there is nothing to divide by. */
export function percentOf(part: number, whole: number): number {
  return whole > 0 ? Math.round((part / whole) * 100) : 0;
}

/** The avatar colour as a CSS value. An unknown key falls back to the first colour, as the profile card does. */
export function avatarFor(key: string): string {
  const known = (AVATAR_KEYS as readonly string[]).includes(key) ? (key as AvatarKey) : 'av1';
  return avatarBackground(known);
}
