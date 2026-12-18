// Generates the PWA icons from public/icons/icon.svg.
// Run from src/RegalElfajr.Web:  node scripts/make-icons.mjs
import { readFile } from 'node:fs/promises';
import sharp from 'sharp';

const dir = new URL('../public/icons/', import.meta.url);
const svg = await readFile(new URL('icon.svg', dir), 'utf8');
const badgeSvg = await readFile(new URL('badge.svg', dir), 'utf8');

// "any" icons get rounded corners; maskable icons stay full-bleed (the OS applies its own mask).
const rounded = svg.replace('<rect id="bg" width="512" height="512"', '<rect id="bg" width="512" height="512" rx="112"');

const outputs = [
  { file: 'icon-192.png', size: 192, source: rounded },
  { file: 'icon-512.png', size: 512, source: rounded },
  { file: 'maskable-192.png', size: 192, source: svg },
  { file: 'maskable-512.png', size: 512, source: svg },
  { file: 'apple-touch-icon.png', size: 180, source: svg },
  { file: 'favicon-32.png', size: 32, source: rounded },
  { file: 'badge-96.png', size: 96, source: badgeSvg },
];

for (const { file, size, source } of outputs) {
  await sharp(Buffer.from(source), { density: (72 * size) / 512 * 4 })
    .resize(size, size)
    .png({ compressionLevel: 9 })
    .toFile(new URL(file, dir).pathname.replace(/^\/([A-Za-z]:)/, '$1'));
  console.log(`icons/${file} (${size}×${size})`);
}
