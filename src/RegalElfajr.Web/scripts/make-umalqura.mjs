// Generates src/shared/umalqura.json from Intl islamic-umalqura covering 1440-1500 AH.
// Committed output is the single source of truth shared by server (embedded) and client (imported).
// Run: node scripts/make-umalqura.mjs   (from src/RegalElfajr.Web)
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '../../..');

const MIN_YEAR = 1440;
const MAX_YEAR = 1500;

const UMM_AL_QURA = new Intl.DateTimeFormat('en-u-ca-islamic-umalqura-nu-latn', {
  day: 'numeric',
  month: 'numeric',
  year: 'numeric',
  timeZone: 'UTC',
});

const pad = n => String(n).padStart(2, '0');

function toKey(d) {
  return `${d.getUTCFullYear()}-${pad(d.getUTCMonth() + 1)}-${pad(d.getUTCDate())}`;
}

function addDays(d, days) {
  return new Date(Date.UTC(d.getUTCFullYear(), d.getUTCMonth(), d.getUTCDate() + days, 12));
}

function hijriOf(d) {
  const parts = UMM_AL_QURA.formatToParts(d);
  const get = t => Number(parts.find(p => p.type === t).value);
  return { year: get('year'), month: get('month'), day: get('day') };
}

function compare(a, b) {
  return a.year - b.year || a.month - b.month || a.day - b.day;
}

function monthRange(hy, hm) {
  const target = { year: hy, month: hm, day: 1 };
  const HIJRI_EPOCH_MS = Date.UTC(622, 6, 16);
  const approxDays = Math.floor((hy - 1) * 354.36667 + (hm - 1) * 29.530589);
  let from = new Date(HIJRI_EPOCH_MS + approxDays * 86_400_000);
  from = new Date(Date.UTC(from.getUTCFullYear(), from.getUTCMonth(), from.getUTCDate(), 12));

  for (let guard = 0; guard < 60; guard++) {
    const c = compare(hijriOf(from), target);
    if (c === 0) break;
    from = addDays(from, c > 0 ? -1 : 1);
  }
  const found = hijriOf(from);
  if (compare(found, target) !== 0) {
    throw new Error(`Failed to locate start of ${hy}/${hm}; landed on ${found.year}/${found.month}/${found.day}`);
  }
  const day30 = addDays(from, 29);
  const days = hijriOf(day30).day === 1 ? 29 : 30;
  return { hy, hm, from: toKey(from), days };
}

const months = [];
for (let hy = MIN_YEAR; hy <= MAX_YEAR; hy++) {
  for (let hm = 1; hm <= 12; hm++) {
    months.push(monthRange(hy, hm));
  }
}

const lines = [
  '{',
  `  "generatedWith": ${JSON.stringify(`node ${process.version} ICU ${process.versions.icu}`)},`,
  `  "minYear": ${MIN_YEAR},`,
  `  "maxYear": ${MAX_YEAR},`,
  '  "months": [',
  ...months.map((m, i) => `    ${JSON.stringify(m)}${i < months.length - 1 ? ',' : ''}`),
  '  ]',
  '}',
];

const target = resolve(root, 'src/shared/umalqura.json');
mkdirSync(dirname(target), { recursive: true });
writeFileSync(target, lines.join('\n') + '\n');
console.log(`${months.length} months (${MIN_YEAR}-${MAX_YEAR} AH) written to src/shared/umalqura.json (node ${process.version} ICU ${process.versions.icu})`);
