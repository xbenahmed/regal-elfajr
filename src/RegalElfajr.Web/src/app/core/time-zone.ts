export const DEFAULT_USER_TIME_ZONE = 'Africa/Cairo';

/**
 * Single source of truth for the user's display and calendar time zone.
 * Phase L will update this to return the user's saved location time zone.
 */
export function userTimeZone(): string {
  return DEFAULT_USER_TIME_ZONE;
}
