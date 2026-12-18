import type { Honor } from '../../../core/models';
import { sacred } from '../../../core/sacred-texts';
import { certificateLines } from './certificate-lines';

const baseHonor: Honor = {
  hy: 1448,
  hm: 7,
  kind: 'global',
  groupName: null,
  rank: 37,
  fajrMosqueDays: 21,
  sentAt: '2027-01-10T09:00:00Z',
};

describe('certificateLines', () => {
  it('formats global honor lines in Arabic-Indic digits by default', () => {
    const lines = certificateLines({ name: 'أحمد', honor: baseHonor, digits: 'ar' });
    expect(lines.brand).toBe('رِجَالُ الفَجْر');
    expect(lines.heading).toBe('شهادة تقدير');
    expect(lines.honorLine).toBe('من أفضل ١٠٠ من رجال الفجر في شهر رجب ١٤٤٨ هـ');
    expect(lines.rankLine).toBe('المركز ٣٧ · ٢١ يوم فجر في المسجد');
    expect(lines.monthLine).toBe('رجب ١٤٤٨ هـ');
    expect(lines.dua).toBe(sacred('dua-congrats').text);
  });

  it('formats group honor lines and respects Latin digits', () => {
    const groupHonor: Honor = { ...baseHonor, kind: 'group', groupName: 'مسجد النور', rank: 2, fajrMosqueDays: 28 };
    const lines = certificateLines({ name: 'أبو بكر', honor: groupHonor, digits: 'latn' });
    expect(lines.honorLine).toBe('من أوائل «مسجد النور» في شهر رجب 1448 هـ');
    expect(lines.rankLine).toBe('المركز 2 · 28 يوم فجر في المسجد');
    expect(lines.monthLine).toBe('رجب 1448 هـ');
    expect(lines.dua).toBe(sacred('dua-congrats').text);
  });
});
