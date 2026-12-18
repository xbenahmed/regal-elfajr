import {
  validateCodePrefix,
  validateDisplayName,
  validateEmail,
  validateInviteCode,
  validateNewPassword,
  validateRecoveryCode,
  validateRequiredPassword,
  validateRequiredText,
} from './validators';

describe('validators', () => {
  it('validates display names with Arabic errors', () => {
    expect(validateDisplayName('')).toBe('اكتب اسمك.');
    expect(validateDisplayName('   ')).toBe('اكتب اسمك.');
    expect(validateDisplayName('أ')).toBe('الاسم لازم يكون حرفين على الأقل.');
    expect(validateDisplayName('أ'.repeat(41))).toBe('الاسم لازم يكون ٤٠ حرف بالكتير.');
    expect(validateDisplayName('أحمد')).toBeNull();
  });

  it('validates email addresses', () => {
    expect(validateEmail('')).toBe('اكتب الإيميل.');
    expect(validateEmail('not-an-email')).toBe('الإيميل شكله مش مظبوط.');
    expect(validateEmail('ahmed@example.com')).toBeNull();
  });

  it('validates passwords', () => {
    expect(validateRequiredPassword('')).toBe('اكتب كلمة السر.');
    expect(validateRequiredPassword('1234')).toBeNull();
    expect(validateNewPassword('')).toBe('اكتب كلمة السر الجديدة.');
    expect(validateNewPassword('1234567')).toBe('كلمة السر لازم تكون ٨ حروف على الأقل.');
    expect(validateNewPassword('12345678')).toBeNull();
  });

  it('validates recovery and invite codes', () => {
    expect(validateRecoveryCode('')).toBe('اكتب كود الاسترجاع.');
    expect(validateRecoveryCode('FJR-ABCD')).toBe('كود الاسترجاع شكله مش مظبوط.');
    expect(validateRecoveryCode('FJR-2345-ABCD')).toBeNull();

    expect(validateInviteCode('')).toBe('اكتب كود المجموعة.');
    expect(validateInviteCode('bad')).toBe('الكود ده مش صحيح أو المجموعة مبقتش موجودة.');
    expect(validateInviteCode('NOOR-7K2MQ')).toBeNull();
  });

  it('validates group code prefix and required text', () => {
    expect(validateCodePrefix('')).toBeNull();
    expect(validateCodePrefix('A')).not.toBeNull();
    expect(validateCodePrefix('NOOR')).toBeNull();
    expect(validateRequiredText('', 'اكتب الرسالة.')).toBe('اكتب الرسالة.');
    expect(validateRequiredText('السلام عليكم', 'اكتب الرسالة.')).toBeNull();
  });
});
