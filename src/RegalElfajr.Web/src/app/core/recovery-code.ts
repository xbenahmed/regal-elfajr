/**
 * Recovery code input formatting (plan M2 Task 12).
 * The code is `FJR-XXXX-XXXX`: an 8-character payload in Crockford base32 (0-9, A-H, J, K, M, N, P-T, V-Z).
 * Typed input is normalised on the fly: upper case, spaces and dashes removed, O→0, I→1, L→1,
 * the optional leading FJR removed, anything outside the alphabet dropped, payload capped at 8.
 */

const PREFIX = 'FJR';
const PAYLOAD_LENGTH = 8;
const CROCKFORD = /[0-9A-HJKMNP-TV-Z]/;

/** Returns the code as the user should see it while typing. Empty input gives ''. */
export function formatRecoveryInput(raw: string): string {
  let text = raw
    .toUpperCase()
    .replace(/[\s-]/g, '')
    .replace(/O/g, '0')
    .replace(/[IL]/g, '1');

  text = Array.from(text).filter(ch => CROCKFORD.test(ch)).join('');

  if (text.startsWith(PREFIX)) {
    text = text.slice(PREFIX.length);
  }

  const payload = text.slice(0, PAYLOAD_LENGTH);
  if (payload.length === 0) {
    return '';
  }

  const first = payload.slice(0, 4);
  const second = payload.slice(4);
  return second.length > 0
    ? `${PREFIX}-${first}-${second}`
    : `${PREFIX}-${first}`;
}
