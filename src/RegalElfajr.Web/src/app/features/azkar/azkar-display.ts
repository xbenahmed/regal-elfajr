export interface ZikrSegment {
  text: string;
  quran: boolean;
}

const REPEAT_NOTE_RE =
  /\s*\([^)]*(?:م[\u064B-\u065F]*ر[\u064B-\u065F]*ا?ت|م[\u064B-\u065F]*ر[\u064B-\u065F]*ة|أ[\u064B-\u065F]*ص[\u064B-\u065F]*ب[\u064B-\u065F]*ح|أ[\u064B-\u065F]*م[\u064B-\u065F]*س[\u064B-\u065F]*ى|ك[\u064B-\u065F]*س[\u064B-\u065F]*ل)[^)]*\)(?:\s*،\s*أَ?وْ\s*\([^)]*\))?\.?/gu;

/**
 * Display-only cleanup for Hisn al-Muslim adhkar without altering `sacred-texts.json`:
 * strips `((` / `))` quotation delimiters and trailing parenthetical repeat notes
 * because the screen already shows the live tap counter.
 */
export function formatZikrDisplay(raw: string): string {
  return raw
    .replace(/\(\(|\)\)/g, '')
    .replace(REPEAT_NOTE_RE, '')
    .replace(/\s+\./g, '.')
    .replace(/ {2,}/g, ' ')
    .trim();
}

/** Splits display text into normal segments and Quranic `﴿...﴾` spans for Amiri Quran styling. */
export function zikrSegments(raw: string): ZikrSegment[] {
  const formatted = formatZikrDisplay(raw);
  return formatted
    .split(/(﴿[^﴾]*﴾)/g)
    .filter(part => part.length > 0)
    .map(part => ({
      text: part,
      quran: part.startsWith('﴿') && part.endsWith('﴾'),
    }));
}
