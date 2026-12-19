import content from '../../../../../docs/content/sacred-texts.json';
import { SacredId, azkar, sacred } from './sacred-texts';

describe('sacred texts', () => {
  const ids: SacredId[] = [
    'verse-nur-37', 'verse-isra-78', 'hadith-dhimmah', 'hadith-mashaain', 'dua-congrats', 'accepted-title', 'credit-dua',
  ];

  it('finds every id the app uses in docs/content/sacred-texts.json with source metadata', () => {
    for (const id of ids) {
      const entry = sacred(id);
      expect(entry.text.length).toBeGreaterThan(0);
      expect(entry.source?.length).toBeGreaterThan(0);
      expect(entry.sourceUrl?.length).toBeGreaterThan(0);
    }
    expect(sacred('verse-isra-78').reference).toBe('سورة الإسراء · ١٧:٧٨');
    for (const raw of content.items) {
      expect(raw.reviewed).toBe(false);
    }
  });

  it('provides verified morning and evening adhkar with positive repeat counts', () => {
    const am = azkar('am');
    const pm = azkar('pm');
    expect(am.length).toBeGreaterThan(0);
    expect(pm.length).toBeGreaterThan(0);
    for (const z of [...am, ...pm]) {
      expect(z.text.length).toBeGreaterThan(0);
      expect(z.repeat).toBeGreaterThan(0);
      expect(z.sourceUrl?.length).toBeGreaterThan(0);
    }
    for (const raw of content.azkar.items) {
      expect(raw.reviewed).toBe(false);
    }
  });

  it('sets hisn-83-am and hisn-83-pm repeat count to 7', () => {
    const am83 = azkar('am').find(z => z.id === 'hisn-83-am');
    const pm83 = azkar('pm').find(z => z.id === 'hisn-83-pm');
    expect(am83?.repeat).toBe(7);
    expect(pm83?.repeat).toBe(7);
  });
});
