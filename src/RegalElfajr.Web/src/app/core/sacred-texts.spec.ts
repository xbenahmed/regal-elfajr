import { SacredId, azkar, sacred } from './sacred-texts';

describe('sacred texts', () => {
  const ids: SacredId[] = [
    'verse-nur-37', 'verse-isra-78', 'hadith-dhimmah', 'hadith-mashaain', 'dua-congrats', 'accepted-title', 'credit-dua',
  ];

  it('finds every id the app uses in docs/content/sacred-texts.json', () => {
    for (const id of ids) {
      expect(sacred(id).text.length).toBeGreaterThan(0);
    }
    expect(sacred('verse-isra-78').reference).toBe('الإسراء ٧٨');
  });

  it('has no adhkar yet (Mohamed adds them from a verified source)', () => {
    expect(azkar('am')).toEqual([]);
    expect(azkar('pm')).toEqual([]);
  });
});
