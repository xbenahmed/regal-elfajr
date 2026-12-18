import { relativeDay } from './relative-day';

describe('relativeDay', () => {
  const today = '2026-12-16';

  it('says النهارده for the same day', () => {
    expect(relativeDay('2026-12-16', today)).toBe('النهارده');
  });

  it('says امبارح for yesterday', () => {
    expect(relativeDay('2026-12-15', today)).toBe('امبارح');
  });

  it('uses the Arabic day count from 2 days back', () => {
    expect(relativeDay('2026-12-14', today)).toBe('من يومين');
    expect(relativeDay('2026-12-13', today)).toBe('من 3 أيام');
    expect(relativeDay('2026-12-06', today)).toBe('من 10 أيام');
    expect(relativeDay('2026-12-05', today)).toBe('من 11 يوم');
  });

  it('says النهارده for a future date', () => {
    expect(relativeDay('2026-12-17', today)).toBe('النهارده');
  });

  it('counts days across a month boundary', () => {
    expect(relativeDay('2026-11-30', '2026-12-02')).toBe('من يومين');
  });

  it('takes the local calendar day of an ISO timestamp', () => {
    const iso = new Date(2026, 11, 14, 10).toISOString();
    expect(relativeDay(iso, '2026-12-16')).toBe('من يومين');
  });
});
