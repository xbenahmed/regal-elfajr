import { addDays, toDateKey } from '../../../core/dates';

/** The banner waits until the 3rd calendar day counted from the first open (PRD G5). */
const SHOW_FROM_DAY_OFFSET = 2;
/** After a dismiss the banner stays hidden for 72 h. */
const DISMISS_HIDE_MS = 72 * 60 * 60 * 1000;

/**
 * Whether the «احفظ تقدّمي» banner should be visible on the Today screen.
 * `firstOpenedAt` and `dismissedAt` are the ISO settings from LocalStore; `now` is the current time.
 * `hasAccount` is true once the device is signed in: the banner is never shown then.
 */
export function shouldShowSaveBanner(
  firstOpenedAt: string | null,
  dismissedAt: string | null,
  now: Date,
  hasAccount: boolean,
): boolean {
  if (hasAccount) {
    return false;
  }
  if (!firstOpenedAt) {
    return false;
  }
  const showFrom = addDays(toDateKey(new Date(firstOpenedAt)), SHOW_FROM_DAY_OFFSET);
  if (toDateKey(now) < showFrom) {
    return false;
  }
  const dismissedRecently = dismissedAt !== null && now.getTime() - new Date(dismissedAt).getTime() < DISMISS_HIDE_MS;
  return !dismissedRecently;
}
