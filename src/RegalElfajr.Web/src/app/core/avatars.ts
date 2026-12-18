/** The five avatar colours. The values come from `--av1` … `--av5` in tokens.css (dark and light). */
export const AVATAR_KEYS = ['av1', 'av2', 'av3', 'av4', 'av5'] as const;

export type AvatarKey = (typeof AVATAR_KEYS)[number];

/** CSS background for an avatar, e.g. `var(--av1)`. Components use it in `style`, never a hex colour. */
export function avatarBackground(key: AvatarKey): string {
  return `var(--${key})`;
}
