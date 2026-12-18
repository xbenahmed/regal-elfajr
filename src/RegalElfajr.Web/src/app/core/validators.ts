import { normalizeInviteCode } from './invite-code';
import { formatRecoveryInput } from './recovery-code';

const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const RECOVERY_RE = /^FJR-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$/;
const CODE_PREFIX_RE = /^[A-Za-z]{2,6}$/;

export function validateDisplayName(
  raw: string,
  opts: { min?: number; max?: number; requiredMessage?: string } = {},
): string | null {
  const min = opts.min ?? 2;
  const max = opts.max ?? 40;
  const value = raw.trim();
  if (!value) {
    return opts.requiredMessage ?? 'اكتب اسمك.';
  }
  if (value.length < min) {
    return 'الاسم لازم يكون حرفين على الأقل.';
  }
  if (value.length > max) {
    return max === 60 ? 'الاسم لازم يكون ٦٠ حرف بالكتير.' : 'الاسم لازم يكون ٤٠ حرف بالكتير.';
  }
  return null;
}

export function validateEmail(raw: string): string | null {
  const value = raw.trim();
  if (!value) {
    return 'اكتب الإيميل.';
  }
  if (value.length > 254 || !EMAIL_RE.test(value)) {
    return 'الإيميل شكله مش مظبوط.';
  }
  return null;
}

export function validateRequiredPassword(raw: string, requiredMessage = 'اكتب كلمة السر.'): string | null {
  if (!raw) {
    return requiredMessage;
  }
  if (raw.length > 128) {
    return 'كلمة السر طويلة أوي.';
  }
  return null;
}

export function validateNewPassword(raw: string): string | null {
  if (!raw) {
    return 'اكتب كلمة السر الجديدة.';
  }
  if (raw.length < 8) {
    return 'كلمة السر لازم تكون ٨ حروف على الأقل.';
  }
  if (raw.length > 128) {
    return 'كلمة السر طويلة أوي.';
  }
  return null;
}

export function validateRecoveryCode(raw: string): string | null {
  const trimmed = raw.trim();
  if (!trimmed) {
    return 'اكتب كود الاسترجاع.';
  }
  const formatted = formatRecoveryInput(trimmed);
  if (!RECOVERY_RE.test(formatted)) {
    return 'كود الاسترجاع شكله مش مظبوط.';
  }
  return null;
}

export function validateInviteCode(raw: string): string | null {
  if (!raw.trim()) {
    return 'اكتب كود المجموعة.';
  }
  if (normalizeInviteCode(raw) === null) {
    return 'الكود ده مش صحيح أو المجموعة مبقتش موجودة.';
  }
  return null;
}

export function validateCodePrefix(raw: string): string | null {
  const value = raw.trim();
  if (!value) {
    return null;
  }
  return CODE_PREFIX_RE.test(value) ? null : 'أول الكود لازم يكون من ٢ لـ٦ حروف إنجليزي.';
}

export function validateMaxLength(raw: string, max: number, tooLongMessage: string): string | null {
  return raw.trim().length > max ? tooLongMessage : null;
}

export function validateRequiredText(raw: string, requiredMessage: string, max?: number, tooLongMessage?: string): string | null {
  const value = raw.trim();
  if (!value) {
    return requiredMessage;
  }
  if (max !== undefined && value.length > max) {
    return tooLongMessage ?? 'النص طويل أوي.';
  }
  return null;
}
