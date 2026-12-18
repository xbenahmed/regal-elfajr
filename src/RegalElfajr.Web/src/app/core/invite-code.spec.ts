import { inviteLink, inviteMessage, normalizeInviteCode, whatsAppInviteUrl } from './invite-code';

describe('normalizeInviteCode', () => {
  it('returns null for empty or whitespace-only input', () => {
    expect(normalizeInviteCode('')).toBeNull();
    expect(normalizeInviteCode('   ')).toBeNull();
    expect(normalizeInviteCode(null)).toBeNull();
    expect(normalizeInviteCode(undefined)).toBeNull();
  });

  it('trims, uppercases and maps O, I and L in the suffix only', () => {
    expect(normalizeInviteCode(' noor-7k2mo ')).toBe('NOOR-7K2M0');
    expect(normalizeInviteCode('fjr-abcil')).toBe('FJR-ABC11');
  });

  it('keeps the O, I and L letters of the prefix', () => {
    expect(normalizeInviteCode('NOOR-7K2MQ')).toBe('NOOR-7K2MQ');
    expect(normalizeInviteCode('lion-7k2mq')).toBe('LION-7K2MQ');
  });

  it('removes every whitespace character before matching', () => {
    expect(normalizeInviteCode('no or - 7k 2mq')).toBe('NOOR-7K2MQ');
  });

  it('returns null when there is no dash', () => {
    expect(normalizeInviteCode('NOOR7K2MQ')).toBeNull();
  });

  it('returns null for a one-letter prefix', () => {
    expect(normalizeInviteCode('N-12345')).toBeNull();
  });

  it('returns null for a suffix that is not exactly 5 characters', () => {
    expect(normalizeInviteCode('NOOR-123')).toBeNull();
    expect(normalizeInviteCode('NOOR-7K2MQ9')).toBeNull();
  });

  it('returns null when the suffix contains another dash', () => {
    expect(normalizeInviteCode('NOOR-7K-2MQ')).toBeNull();
  });
});

describe('inviteLink', () => {
  it('builds the join URL under the origin', () => {
    expect(inviteLink('NOOR-7K2MQ', 'https://x.app')).toBe('https://x.app/join/NOOR-7K2MQ');
  });

  it('strips one trailing slash from the origin', () => {
    expect(inviteLink('NOOR-7K2MQ', 'https://x.app/')).toBe('https://x.app/join/NOOR-7K2MQ');
  });
});

describe('whatsAppInviteUrl', () => {
  it('encodes the Arabic invite message for WhatsApp', () => {
    const link = 'https://x.app/join/FJR-7K2MQ';
    const url = whatsAppInviteUrl('شلة الفجر', link);
    expect(url).toBe(`https://wa.me/?text=${encodeURIComponent(inviteMessage('شلة الفجر', link))}`);
  });
});
