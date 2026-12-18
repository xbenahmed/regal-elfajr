/**
 * Group invite codes (plan M3 Task 12). Mirrors `InviteCodes.Normalize` on the server.
 * A code is `PREFIX-XXXXX`: a 2–6 letter prefix and 5 Crockford base32 characters.
 * Input is normalised: all whitespace removed, upper case. The prefix keeps its letters (NOOR has an O);
 * in the suffix O→0 and I or L→1.
 */

const CODE = /^([A-Z]{2,6})-([0-9A-Z]{5})$/;

/** Returns the canonical code, or null when the input cannot be a valid code. */
export function normalizeInviteCode(raw: string | null | undefined): string | null {
  if (raw == null || raw.trim() === '') {
    return null;
  }

  const text = raw.replace(/\s/g, '').toUpperCase();
  const dash = text.indexOf('-');
  if (dash < 0) {
    return null;
  }

  const prefix = text.slice(0, dash);
  const suffix = text.slice(dash + 1).replace(/O/g, '0').replace(/[IL]/g, '1');
  const code = `${prefix}-${suffix}`;
  return CODE.test(code) ? code : null;
}

/** The join link for a code, e.g. `https://x.app/join/NOOR-7K2MQ`. One trailing slash on the origin is ignored. */
export function inviteLink(code: string, origin: string): string {
  const base = origin.endsWith('/') ? origin.slice(0, -1) : origin;
  return `${base}/join/${code}`;
}

/** Arabic invite message shared via clipboard, Web Share API, or WhatsApp. */
export function inviteMessage(groupName: string, link: string): string {
  return `انضم لمجموعة «${groupName}» في رجال الفجر: ${link}`;
}

/** Direct WhatsApp share link (`wa.me`) with pre-filled Arabic invite text. */
export function whatsAppInviteUrl(groupName: string, link: string): string {
  return `https://wa.me/?text=${encodeURIComponent(inviteMessage(groupName, link))}`;
}
