// Generates tests/RegalElfajr.Tests/Fixtures/prayer-times.json: the real adhan-js output the C# port must match to the minute.
// Run: node scripts/make-prayer-fixtures.mjs   (from src/RegalElfajr.Web)
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { Coordinates, CalculationMethod, Madhab, PrayerTimes } from 'adhan';

const here = dirname(fileURLToPath(import.meta.url));
const root = resolve(here, '../../..');
const governorates = JSON.parse(readFileSync(resolve(root, 'src/shared/governorates.json'), 'utf8'));
const adhanVersion = JSON.parse(readFileSync(resolve(here, '../node_modules/adhan/package.json'), 'utf8')).version;

function params() {
  const p = CalculationMethod.Egyptian();
  p.madhab = Madhab.Shafi;
  return p;
}

// ---- dates -------------------------------------------------------------------------------------
const dates = [];
for (let m = 1; m <= 12; m++) {
  dates.push([2026, m, 1], [2026, m, 15]);
}
dates.push([2026, 4, 23], [2026, 4, 24], [2026, 4, 25], [2026, 10, 29], [2026, 10, 30], [2026, 10, 31]);
dates.push([2026, 6, 21], [2026, 12, 15], [2026, 12, 21], [2027, 3, 20], [2028, 2, 29]);
const seen = new Set();
const unique = dates.filter(([y, m, d]) => {
  const k = `${y}-${m}-${d}`;
  if (seen.has(k)) return false;
  seen.add(k);
  return true;
});

// ---- Egypt DST sanity (fails loudly if tzdata disagrees) ----------------------------------------
function cairoOffsetHours(y, m, d) {
  const noonUtc = new Date(Date.UTC(y, m - 1, d, 12));
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Cairo', hour: 'numeric', hour12: false,
  }).formatToParts(noonUtc);
  return Number(parts.find(p => p.type === 'hour').value) - 12;
}
const dstExpect = [[2026, 4, 23, 2], [2026, 4, 24, 3], [2026, 10, 29, 3], [2026, 10, 30, 2]];
for (const [y, m, d, off] of dstExpect) {
  const got = cairoOffsetHours(y, m, d);
  if (got !== off) throw new Error(`tzdata: Africa/Cairo offset on ${y}-${m}-${d} is +${got}, expected +${off}. Adjust the DST dates.`);
}

// ---- helpers -------------------------------------------------------------------------------------
const pad = n => String(n).padStart(2, '0');
function clock(date) {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Cairo', hour: 'numeric', minute: '2-digit', hour12: true,
  }).formatToParts(date);
  const get = t => parts.find(p => p.type === t).value;
  return `${get('hour')}:${get('minute')} ${get('dayPeriod').toUpperCase() === 'AM' ? 'ص' : 'م'}`;
}
function hm24(date) {
  const parts = new Intl.DateTimeFormat('en-GB', {
    timeZone: 'Africa/Cairo', hour: '2-digit', minute: '2-digit', hour12: false,
  }).formatToParts(date);
  const get = t => parts.find(p => p.type === t).value;
  return `${get('hour')}:${get('minute')}`;
}
const KEYS = ['fajr', 'sunrise', 'dhuhr', 'asr', 'maghrib', 'isha'];

const rows = [];
for (const g of governorates) {
  for (const [y, m, d] of unique) {
    const t = new PrayerTimes(new Coordinates(g.lat, g.lng), new Date(y, m - 1, d, 12), params());
    const utc = {};
    const cairoClock = {};
    const cairo24 = {};
    for (const k of KEYS) {
      if (t[k].getUTCSeconds() !== 0 || t[k].getUTCMilliseconds() !== 0) throw new Error(`not a whole minute: ${g.id} ${y}-${m}-${d} ${k}`);
      utc[k] = t[k].toISOString();
      cairoClock[k] = clock(t[k]);
      cairo24[k] = hm24(t[k]);
    }
    rows.push({ governorate: g.id, date: `${y}-${pad(m)}-${pad(d)}`, utc, cairoClock, cairo24 });
  }
}

// ---- the Cairo vector (Cairo 2026-12-15 local, as shown in the app) -------------------------------
const cairo = rows.find(r => r.governorate === 'cairo' && r.date === '2026-12-15');
const vector = { fajr: '05:11', sunrise: '06:43', dhuhr: '11:51', asr: '14:38', maghrib: '16:57', isha: '18:20' };
for (const k of KEYS) {
  if (cairo.cairo24[k] !== vector[k]) throw new Error(`Cairo vector mismatch for ${k}: ${cairo.cairo24[k]} != ${vector[k]}`);
}

const out = {
  adhanVersion,
  method: 'Egyptian',
  madhab: 'Shafi',
  generatedAt: new Date().toISOString(),
  rows,
};
const target = resolve(root, 'tests/RegalElfajr.Tests/Fixtures/prayer-times.json');
mkdirSync(dirname(target), { recursive: true });
writeFileSync(target, JSON.stringify(out, null, 1) + '\n');
console.log(`${rows.length} rows (${governorates.length} governorates x ${unique.length} dates)`);
console.log('Cairo vector OK');
