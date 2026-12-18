import { CertificateData, certificateLines } from './certificate-lines';

const WIDTH = 1080;
const HEIGHT = 1350;
const MAX_TEXT_WIDTH = 860;

function readToken(name: string): string {
  return getComputedStyle(document.documentElement).getPropertyValue(name).trim();
}

function drawRosette(ctx: CanvasRenderingContext2D, cx: number, cy: number, size: number, color: string): void {
  const scale = size / 24;
  ctx.save();
  ctx.translate(cx, cy);
  ctx.scale(scale, scale);
  ctx.strokeStyle = color;
  ctx.globalAlpha = 0.25;
  ctx.lineWidth = 0.5;
  for (const angle of [0, Math.PI / 4]) {
    ctx.save();
    ctx.rotate(angle);
    ctx.strokeRect(-6, -6, 12, 12);
    ctx.restore();
  }
  ctx.beginPath();
  ctx.arc(0, 0, 3, 0, Math.PI * 2);
  ctx.stroke();
  ctx.restore();
}

function wrapLines(ctx: CanvasRenderingContext2D, text: string, maxWidth: number, maxLines: number): string[] {
  const words = text.split(' ');
  const lines: string[] = [];
  let current = '';
  for (const w of words) {
    const candidate = current ? `${current} ${w}` : w;
    if (ctx.measureText(candidate).width <= maxWidth) {
      current = candidate;
    } else {
      if (current) {
        lines.push(current);
      }
      current = w;
      if (lines.length === maxLines - 1) {
        break;
      }
    }
  }
  const consumedCount = lines.join(' ').split(' ').filter(Boolean).length;
  const remaining = current
    ? words.slice(consumedCount).join(' ')
    : '';
  if (remaining) {
    lines.push(remaining);
  }
  return lines.slice(0, maxLines);
}

function roundedRect(ctx: CanvasRenderingContext2D, x: number, y: number, w: number, h: number, r: number): void {
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.lineTo(x + w - r, y);
  ctx.quadraticCurveTo(x + w, y, x + w, y + r);
  ctx.lineTo(x + w, y + h - r);
  ctx.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
  ctx.lineTo(x + r, y + h);
  ctx.quadraticCurveTo(x, y + h, x, y + h - r);
  ctx.lineTo(x, y + r);
  ctx.quadraticCurveTo(x, y, x + r, y);
  ctx.closePath();
}

export async function makeCertificate(data: CertificateData): Promise<'shared' | 'downloaded'> {
  if (document.fonts) {
    await Promise.all([
      document.fonts.load('700 64px "Aref Ruqaa"'),
      document.fonts.load('400 40px "IBM Plex Sans Arabic"'),
      document.fonts.load('600 44px "IBM Plex Sans Arabic"'),
      document.fonts.load('400 44px "Amiri"'),
    ]);
  }

  const lines = certificateLines(data);
  const bg = readToken('--bg');
  const sf = readToken('--sf');
  const gbd = readToken('--gbd');
  const gic = readToken('--gic');
  const gtx = readToken('--gtx');
  const hi = readToken('--hi');
  const tx = readToken('--tx');
  const tx2 = readToken('--tx2');
  const tx4 = readToken('--tx4');
  const sacredColor = readToken('--sacred');

  const canvas = document.createElement('canvas');
  canvas.width = WIDTH;
  canvas.height = HEIGHT;
  const ctx = canvas.getContext('2d');
  if (!ctx) {
    throw new Error('Canvas 2D context unavailable');
  }

  ctx.direction = 'rtl';
  ctx.textAlign = 'center';

  ctx.fillStyle = bg;
  ctx.fillRect(0, 0, WIDTH, HEIGHT);

  roundedRect(ctx, 60, 60, WIDTH - 120, HEIGHT - 120, 48);
  ctx.fillStyle = sf;
  ctx.fill();
  ctx.lineWidth = 3;
  ctx.strokeStyle = gbd;
  ctx.stroke();

  drawRosette(ctx, WIDTH - 150, 150, 160, gic);
  drawRosette(ctx, 150, HEIGHT - 150, 160, gic);

  const cx = WIDTH / 2;

  ctx.fillStyle = gtx;
  ctx.font = '700 64px "Aref Ruqaa", serif';
  ctx.fillText(lines.brand, cx, 220);

  ctx.fillStyle = tx2;
  ctx.font = '600 44px "IBM Plex Sans Arabic", sans-serif';
  ctx.fillText(lines.heading, cx, 330);

  ctx.fillStyle = tx4;
  ctx.font = '400 34px "IBM Plex Sans Arabic", sans-serif';
  ctx.fillText(lines.forLabel, cx, 420);

  // Shrink display name font if wider than MAX_TEXT_WIDTH.
  let nameSize = 96;
  ctx.font = `700 ${nameSize}px "Aref Ruqaa", serif`;
  while (nameSize > 44 && ctx.measureText(lines.name).width > MAX_TEXT_WIDTH) {
    nameSize -= 4;
    ctx.font = `700 ${nameSize}px "Aref Ruqaa", serif`;
  }
  ctx.fillStyle = hi;
  ctx.fillText(lines.name, cx, 530);

  ctx.fillStyle = tx;
  ctx.font = '400 40px "IBM Plex Sans Arabic", sans-serif';
  const honorLines = wrapLines(ctx, lines.honorLine, MAX_TEXT_WIDTH, 2);
  honorLines.forEach((line, idx) => ctx.fillText(line, cx, 640 + idx * 54));

  ctx.fillStyle = hi;
  ctx.font = '600 40px "IBM Plex Sans Arabic", sans-serif';
  ctx.fillText(lines.rankLine, cx, 760);

  ctx.fillStyle = sacredColor;
  ctx.font = '400 44px "Amiri", serif';
  const duaLines = wrapLines(ctx, lines.dua, MAX_TEXT_WIDTH, 3);
  duaLines.forEach((line, idx) => ctx.fillText(line, cx, 880 + idx * 68));

  ctx.fillStyle = tx4;
  ctx.font = '400 32px "IBM Plex Sans Arabic", sans-serif';
  ctx.fillText(lines.monthLine, cx, 1200);

  const blob = await new Promise<Blob>((resolve, reject) =>
    canvas.toBlob(b => (b ? resolve(b) : reject(new Error('Failed to render PNG'))), 'image/png'),
  );
  const fileName = `regal-elfajr-${data.honor.hy}-${data.honor.hm}.png`;
  const file = new File([blob], fileName, { type: 'image/png' });

  if (typeof navigator !== 'undefined' && navigator.canShare?.({ files: [file] })) {
    try {
      await navigator.share({ files: [file], title: lines.heading });
    } catch (err) {
      if ((err as { name?: string })?.name !== 'AbortError') {
        throw err;
      }
    }
    return 'shared';
  }

  const url = URL.createObjectURL(blob);
  try {
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    link.remove();
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return 'downloaded';
}
