import { loginPlan, nextDelay } from './account-rules';

describe('account rules', () => {
  it('merges a guest into the account that signs in', () => {
    expect(loginPlan(null, 'u1')).toBe('merge');
  });

  it('continues when the same user signs in again', () => {
    expect(loginPlan('u1', 'u1')).toBe('continue');
  });

  it('wipes the device when another user signs in', () => {
    expect(loginPlan('u1', 'u2')).toBe('wipe');
  });

  it('backs off from 5 seconds, doubling, capped at 5 minutes', () => {
    expect([0, 1, 2, 3].map(nextDelay)).toEqual([5_000, 10_000, 20_000, 40_000]);
    expect(nextDelay(6)).toBe(300_000);
    expect(nextDelay(50)).toBe(300_000);
    expect(nextDelay(-3)).toBe(5_000);
  });
});
