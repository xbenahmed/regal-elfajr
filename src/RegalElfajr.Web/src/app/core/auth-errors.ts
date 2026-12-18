import { HttpErrorResponse } from '@angular/common/http';

/**
 * Error codes returned by the auth API, mapped to the Arabic copy in PRD / plan M2 Appendix A.
 * The copy is fixed (Mohamed reviews it): do not reword it here.
 */
export type AuthError =
  | 'invalid_input'
  | 'weak_password'
  | 'email_taken'
  | 'invalid_credentials'
  | 'locked_out'
  | 'rate_limited'
  | 'invalid_recovery'
  | 'wrong_password'
  | 'super_admin'
  | 'invalid_code'
  | 'too_many_groups'
  | 'group_create_limit'
  | 'out_of_scope'
  | 'too_many_recipients'
  | 'user_not_found'
  | 'month_unavailable'
  | 'not_final'
  | 'group_not_found'
  | 'encouragement_daily_limit'
  | 'encouragement_pair_limit'
  | 'encouragement_disabled'
  | 'inactive_encourage_daily_limit'
  | 'template_not_found'
  | 'report_not_found'
  | 'report_daily_limit'
  | 'invalid_recipient_token'
  | 'offline'
  | 'error';

/** Every code, for runtime checks. */
export const AUTH_ERRORS: readonly AuthError[] = [
  'invalid_input', 'weak_password', 'email_taken', 'invalid_credentials', 'locked_out', 'rate_limited',
  'invalid_recovery', 'wrong_password', 'super_admin', 'invalid_code', 'too_many_groups', 'group_create_limit', 'out_of_scope',
  'too_many_recipients', 'user_not_found', 'month_unavailable', 'not_final', 'group_not_found',
  'encouragement_daily_limit', 'encouragement_pair_limit', 'encouragement_disabled', 'inactive_encourage_daily_limit',
  'template_not_found', 'report_not_found', 'report_daily_limit', 'invalid_recipient_token', 'offline', 'error',
];

const GENERIC = 'حصلت مشكلة، جرّب تاني كمان شوية.';

const AUTH_ERROR_TEXT: Record<AuthError, string> = {
  invalid_input: 'راجع البيانات وجرّب تاني.',
  weak_password: 'كلمة السر لازم تكون ٨ حروف على الأقل.',
  email_taken: 'الإيميل ده عليه حساب بالفعل. جرّب تدخل بيه.',
  invalid_credentials: 'الإيميل أو كلمة السر مش مظبوطين.',
  locked_out: 'محاولات غلط كتير. استنى ربع ساعة وجرّب تاني.',
  rate_limited: 'محاولات كتير. استنى شوية وجرّب تاني.',
  invalid_recovery: 'الإيميل أو الكود مش مظبوطين.',
  wrong_password: 'كلمة السر مش مظبوطة.',
  super_admin: GENERIC,
  invalid_code: 'الكود ده مش صحيح أو المجموعة مبقتش موجودة.',
  too_many_groups: 'وصلت للحد الأقصى (١٠ مجموعات). اخرج من واحدة الأول.',
  group_create_limit: 'وصلت للحد الأقصى (٣ مجموعات من إنشائك).',
  out_of_scope: 'مالكش صلاحية على ده.',
  too_many_recipients: 'عدد كبير أوي. ابعت لـ٥٠٠ بالكتير مرة واحدة.',
  user_not_found: 'مفيش حساب بالإيميل ده. اكتب اسمه عشان نعمله حساب.',
  month_unavailable: 'الترتيب ده مش متاح.',
  not_final: 'الشهر لسه ماخلصش، استنى النتيجة النهائية.',
  group_not_found: 'المجموعة دي مش موجودة أو إنت مش فيها.',
  encouragement_daily_limit: 'وصلت للحد اليومي للتشجيع (١٠ رسائل).',
  encouragement_pair_limit: 'بعت تشجيع للصديق ده النهارده بالفعل.',
  encouragement_disabled: 'الصديق ده قافل استقبال رسائل التشجيع.',
  inactive_encourage_daily_limit: 'تم إرسال تشجيع المتغيبين للمجموعة دي النهارده بالفعل.',
  template_not_found: 'عبارة التشجيع دي مش متاحة.',
  report_not_found: 'البلاغ ده مش موجود.',
  report_daily_limit: 'وصلت للحد اليومي للبلاغات (٥ بلاغات).',
  invalid_recipient_token: 'الرابط ده منتهي أو مش صالح للمجموعة دي. حدّث الصفحة وجرّب تاني.',
  offline: 'محتاج نت للخطوة دي.',
  error: GENERIC,
};

/** The Arabic line for an auth error code. Unknown codes (and `super_admin`) get the generic line. */
export function authErrorText(code: AuthError | string): string {
  return Object.prototype.hasOwnProperty.call(AUTH_ERROR_TEXT, code)
    ? AUTH_ERROR_TEXT[code as AuthError]
    : GENERIC;
}

/** Maps a ProblemDetails / HttpErrorResponse from an API call to an AuthError code. */
export function httpErrorToAuthError(err: unknown): AuthError {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) {
      return 'offline';
    }
    const code = (err.error as { code?: string } | null)?.code;
    if (code && AUTH_ERRORS.includes(code as AuthError)) {
      return code as AuthError;
    }
    if (err.status === 429) {
      return 'rate_limited';
    }
  }
  return 'error';
}
