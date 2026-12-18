import { toArabicDigits } from '../../../core/digits';
import { HIJRI_MONTHS } from '../../../core/hijri.service';
import type { DigitsSetting, Honor } from '../../../core/models';
import { sacred } from '../../../core/sacred-texts';

export interface CertificateData {
  name: string;
  honor: Honor;
  digits: DigitsSetting;
}

export interface CertificateLines {
  brand: string;
  heading: string;
  forLabel: string;
  name: string;
  honorLine: string;
  rankLine: string;
  dua: string;
  monthLine: string;
}

export function certificateLines(data: CertificateData): CertificateLines {
  const fmt = (text: string): string => (data.digits === 'latn' ? text : toArabicDigits(text));
  const monthName = HIJRI_MONTHS[data.honor.hm - 1] ?? '';

  const honorLine =
    data.honor.kind === 'global'
      ? fmt(`من أفضل 100 من رجال الفجر في شهر ${monthName} ${data.honor.hy} هـ`)
      : fmt(`من أوائل «${data.honor.groupName ?? ''}» في شهر ${monthName} ${data.honor.hy} هـ`);

  return {
    brand: 'رِجَالُ الفَجْر',
    heading: 'شهادة تقدير',
    forLabel: 'الشهادة دي لـ',
    name: data.name,
    honorLine,
    rankLine: fmt(`المركز ${data.honor.rank} · ${data.honor.fajrMosqueDays} يوم فجر في المسجد`),
    dua: sacred('dua-congrats').text,
    monthLine: fmt(`${monthName} ${data.honor.hy} هـ`),
  };
}
