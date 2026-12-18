// The only source of Quran, hadith, dua and adhkar text: docs/content/sacred-texts.json.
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
  source?: string;
  sourceUrl?: string;
  grading?: string;
}

export interface Zikr {
  id: string;
  period: 'am' | 'pm';
  text: string;
  repeat: number;
  reference: string;
  source?: string;
  sourceUrl?: string;
}

const ITEMS = content.items as readonly SacredText[];

export function sacred(id: SacredId): SacredText {
  const item = ITEMS.find(i => i.id === id);
  if (!item) {
    throw new Error(`Missing sacred text "${id}" in docs/content/sacred-texts.json`);
  }
  return item;
}

/** Morning and evening adhkar loaded from docs/content/sacred-texts.json. */
export function azkar(period: 'am' | 'pm'): Zikr[] {
  return (content.azkar.items as unknown as readonly Zikr[]).filter(z => z.period === period);
}
