const ARABIC_INDIC = '٠١٢٣٤٥٦٧٨٩';

/** Replaces 0-9 with Arabic-Indic digits (٠-٩); everything else is kept. */
export function toArabicDigits(text: string): string {
  return text.replace(/[0-9]/g, d => ARABIC_INDIC[Number(d)]);
}
