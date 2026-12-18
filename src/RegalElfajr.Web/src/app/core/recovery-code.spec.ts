import { formatRecoveryInput } from './recovery-code';

describe('formatRecoveryInput', () => {
  it('returns an empty string for empty input', () => {
    expect(formatRecoveryInput('')).toBe('');
  });

  it('inserts dashes progressively as the user types', () => {
    expect(formatRecoveryInput('A')).toBe('FJR-A');
    expect(formatRecoveryInput('ABCD')).toBe('FJR-ABCD');
    expect(formatRecoveryInput('ABCDE')).toBe('FJR-ABCD-E');
    expect(formatRecoveryInput('ABCDEFGH')).toBe('FJR-ABCD-EFGH');
  });

  it('uppercases and strips spaces and dashes', () => {
    expect(formatRecoveryInput('abcd efgh')).toBe('FJR-ABCD-EFGH');
    expect(formatRecoveryInput('ab-cd-ef-gh')).toBe('FJR-ABCD-EFGH');
  });

  it('accepts a pasted full code with the FJR prefix', () => {
    expect(formatRecoveryInput('FJR-ABCD-EFGH')).toBe('FJR-ABCD-EFGH');
    expect(formatRecoveryInput('fjr-abcd-efgh')).toBe('FJR-ABCD-EFGH');
  });

  it('maps O to 0 and I or L to 1', () => {
    expect(formatRecoveryInput('o0il')).toBe('FJR-0011');
  });

  it('keeps only Crockford base32 characters', () => {
    // U is not in Crockford base32; punctuation is dropped.
    expect(formatRecoveryInput('U#Z9!')).toBe('FJR-Z9');
  });

  it('caps the payload at 8 characters', () => {
    expect(formatRecoveryInput('ABCDEFGHJKMN')).toBe('FJR-ABCD-EFGH');
  });

  it('keeps a payload that itself starts with FJR when typed one character at a time', () => {
    let value = '';
    for (const ch of 'FJRA') {
      value = formatRecoveryInput(value + ch);
    }
    expect(value).toBe('FJR-FJRA');
  });
});
