import { authErrorText, type AuthError } from './auth-errors';

describe('authErrorText', () => {
  it('returns the Appendix A line for each known error code', () => {
    const expected: Record<AuthError, string> = {
      invalid_input: 'راجع البيانات وجرّب تاني.',
      weak_password: 'كلمة السر لازم تكون ٨ حروف على الأقل.',
      email_taken: 'الإيميل ده عليه حساب بالفعل. جرّب تدخل بيه.',
      invalid_credentials: 'الإيميل أو كلمة السر مش مظبوطين.',
      locked_out: 'محاولات غلط كتير. استنى ربع ساعة وجرّب تاني.',
      rate_limited: 'محاولات كتير. استنى شوية وجرّب تاني.',
      invalid_recovery: 'الإيميل أو الكود مش مظبوطين.',
      wrong_password: 'كلمة السر مش مظبوطة.',
      super_admin: 'حصلت مشكلة، جرّب تاني كمان شوية.',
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
      error: 'حصلت مشكلة، جرّب تاني كمان شوية.',
    };
    for (const code of Object.keys(expected) as AuthError[]) {
      expect(authErrorText(code)).toBe(expected[code]);
    }
  });

  it('falls back to the generic error line for super_admin and unknown codes', () => {
    const generic = 'حصلت مشكلة، جرّب تاني كمان شوية.';
    expect(authErrorText('super_admin')).toBe(generic);
    expect(authErrorText('something_new')).toBe(generic);
    expect(authErrorText('')).toBe(generic);
  });
});
