import { azkar } from '../../core/sacred-texts';
import { formatZikrDisplay, zikrSegments } from './azkar-display';

describe('azkar display formatting', () => {
  it('strips (( )) and repeat notes from every stored zikr without losing evening notes', () => {
    for (const item of [...azkar('am'), ...azkar('pm')]) {
      const display = formatZikrDisplay(item.text);
      expect(display).not.toContain('((');
      expect(display).not.toContain('))');
      expect(display).not.toContain('مائة');
      expect(display).not.toContain('ثلاثَ');
      expect(display).not.toContain('أربعَ');
      expect(display).not.toContain('سَبْعَ');
      expect(display).not.toContain('عشرَ');
      expect(display).not.toContain('إذا أصبح');
      expect(display).not.toContain('إذا أمسى)');
      expect(display.length).toBeGreaterThan(0);
    }

    const withEveningNote = formatZikrDisplay(azkar('am').find(z => z.id === 'hisn-80-am')!.text);
    expect(withEveningNote).toContain('[ وإذا أمسى قال:');
  });

  it('marks ﴿...﴾ Quran spans for Amiri Quran while keeping surrounding text non-Quran', () => {
    const kursi = zikrSegments(azkar('am').find(z => z.id === 'hisn-75-am')!.text);
    expect(kursi.some(s => !s.quran && s.text.includes('أَعُوذُ'))).toBe(true);
    expect(kursi.some(s => s.quran && s.text.startsWith('﴿') && s.text.endsWith('﴾'))).toBe(true);

    const quls = zikrSegments(azkar('am').find(z => z.id === 'hisn-76-am')!.text);
    expect(quls.filter(s => s.quran)).toHaveLength(3);

    const dhikr = zikrSegments(azkar('am').find(z => z.id === 'hisn-91-am')!.text);
    expect(dhikr).toEqual([{ text: 'سُبْحَانَ اللَّهِ وَبِحَمْدِهِ', quran: false }]);
  });
});
