// The only source of Quran, hadith, dua and adhkar text: docs/content/sacred-texts.json.
// Never type a religious text in a component or edit it here; Mohamed maintains that file.
import content from '../../../../../docs/content/sacred-texts.json';

export type SacredKind = 'quran' | 'hadith' | 'dua';

export type SacredId =
  | 'verse-nur-37'
  | 'verse-isra-78'
  | 'hadith-dhimmah'
  | 'hadith-mashaain'
  | 'dua-congrats'
  | 'accepted-title'
  | 'credit-dua';

export interface SacredText {
  id: SacredId;
  kind: SacredKind;
  text: string;
  reference: string;
}

export interface Zikr {
  id: string;
  period: 'am' | 'pm';
  text: string;
  repeat: number;
  reference: string;
}

const ITEMS = content.items as readonly SacredText[];

export function sacred(id: SacredId): SacredText {
  const item = ITEMS.find(i => i.id === id);
  if (!item) {
    throw new Error(`Missing sacred text "${id}" in docs/content/sacred-texts.json`);
  }
  return item;
}

/** Morning/evening adhkar. Empty until Mohamed adds them from a verified source. */
export function azkar(period: 'am' | 'pm'): Zikr[] {
  return (content.azkar.items as unknown as readonly Zikr[]).filter(z => z.period === period);
}
