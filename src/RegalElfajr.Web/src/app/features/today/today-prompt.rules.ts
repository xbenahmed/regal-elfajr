import type { PushState } from '../../core/push-support';

const DAY_MS = 24 * 60 * 60 * 1000;
/** After a dismiss the push card stays hidden for 7 days. */
const DISMISS_HIDE_MS = 7 * DAY_MS;
/** When the server has no keys, the card stays hidden for 24 h. */
const UNAVAILABLE_HIDE_MS = DAY_MS;

/**
 * Whether the Today push card («عاوز نفكّرك قبل الفجر؟») should be visible.
 * `dismissedAt` and `unavailableAt` are the ISO settings from LocalStore; `now` is the current time.
 */
export function pushCardVisible(
  state: PushState,
  ready: boolean,
  dismissedAt: string | null,
  unavailableAt: string | null,
  now: Date,
): boolean {
  const wanted = (state === 'off' && ready) || state === 'ios-install-first';
  if (!wanted) {
    return false;
  }
  if (dismissedAt !== null && now.getTime() - new Date(dismissedAt).getTime() < DISMISS_HIDE_MS) {
    return false;
  }
  if (unavailableAt !== null && now.getTime() - new Date(unavailableAt).getTime() < UNAVAILABLE_HIDE_MS) {
    return false;
  }
  return true;
}

/**
 * The preposition before a reminder label: «بنص ساعة» (letter) but «بـ٥ دقايق» (digit).
 * The label is Latin-digit text from push-reminders.json; the arDigits pipe localizes it afterwards.
 */
export function reminderPrefix(label: string): string {
  return /^\p{L}/u.test(label) ? 'ب' : 'بـ';
}
