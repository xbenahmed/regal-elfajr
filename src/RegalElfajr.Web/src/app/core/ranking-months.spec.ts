import { currentAndPrevious, defaultMonth, monthKey } from './ranking-months';

describe('ranking-months', () => {
  it('formats monthKey with zero-padded month', () => {
    expect(monthKey({ hy: 1448, hm: 7 })).toBe('1448-07');
    expect(monthKey({ hy: 1448, hm: 12 })).toBe('1448-12');
  });

  it('computes current and previous month across Hijri year boundary', () => {
    expect(currentAndPrevious({ year: 1448, month: 1, day: 2 })).toEqual({
      current: { hy: 1448, hm: 1 },
      previous: { hy: 1447, hm: 12 },
    });
    expect(currentAndPrevious({ year: 1448, month: 7, day: 15 })).toEqual({
      current: { hy: 1448, hm: 7 },
      previous: { hy: 1448, hm: 6 },
    });
  });

  it('defaults to previous on days 1-3 and current from day 4 onward', () => {
    expect(defaultMonth({ year: 1448, month: 8, day: 1 })).toBe('previous');
    expect(defaultMonth({ year: 1448, month: 8, day: 3 })).toBe('previous');
    expect(defaultMonth({ year: 1448, month: 8, day: 4 })).toBe('current');
  });
});
