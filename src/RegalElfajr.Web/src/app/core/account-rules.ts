/** What to do with the logs already on the device when `newUserId` signs in. */
export type LoginPlan = 'merge' | 'continue' | 'wipe';

/**
 * - guest device (no owner): merge, the guest rows become the user's through the first normal sync;
 * - the same user again: continue;
 * - another user: wipe the device logs first, so one person's data never lands in another's account.
 */
export function loginPlan(ownerId: string | null, newUserId: string): LoginPlan {
  if (ownerId === null) {
    return 'merge';
  }
  return ownerId === newUserId ? 'continue' : 'wipe';
}

const BASE_DELAY_MS = 5_000;
const MAX_DELAY_MS = 300_000;

/** Wait before retry number `attempt` (0-based): 5 s, doubling, at most 5 minutes. */
export function nextDelay(attempt: number): number {
  const n = Math.max(0, Math.floor(attempt));
  return Math.min(MAX_DELAY_MS, BASE_DELAY_MS * 2 ** Math.min(n, 20));
}
