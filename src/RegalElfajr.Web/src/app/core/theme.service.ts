import { DOCUMENT, Injectable, computed, effect, inject, signal } from '@angular/core';
import { LocalStore } from './local-store.service';
import { ThemeSetting } from './models';

export type { ThemeSetting };

// These two mirror --bg in tokens.css. A <meta name="theme-color"> cannot read CSS variables,
// so keep them in sync with the tokens by hand.
const THEME_COLOR_LIGHT = '#F8F3EA';
const THEME_COLOR_DARK = '#0B0A16';

// The script public/theme-init.js (loaded by src/index.html) reads the same key before first paint; keep the two in sync.
const STORAGE_KEY = 'rf.theme';
const LIGHT_QUERY = '(prefers-color-scheme: light)';

function isThemeSetting(value: unknown): value is ThemeSetting {
  return value === 'system' || value === 'dark' || value === 'light';
}

function readStoredSetting(): ThemeSetting {
  try {
    const stored: unknown = localStorage.getItem(STORAGE_KEY);
    return isThemeSetting(stored) ? stored : 'light';
  } catch {
    // localStorage can throw (private mode, blocked storage).
    return 'light';
  }
}

function writeStoredSetting(theme: ThemeSetting): void {
  try {
    localStorage.setItem(STORAGE_KEY, theme);
  } catch {
    // Storage unavailable: the choice still applies for this session.
  }
}

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly doc = inject(DOCUMENT);
  private readonly store = inject(LocalStore);
  private readonly media: MediaQueryList | null =
    typeof matchMedia === 'function' ? matchMedia(LIGHT_QUERY) : null;

  readonly setting = signal<ThemeSetting>(readStoredSetting());
  private readonly osPrefersLight = signal<boolean>(this.media?.matches ?? true);
  private lastAccountTheme: ThemeSetting | null = null;

  readonly isLight = computed(
    () => this.setting() === 'light' || (this.setting() === 'system' && this.osPrefersLight()),
  );

  constructor() {
    this.media?.addEventListener('change', (event: MediaQueryListEvent) => {
      this.osPrefersLight.set(event.matches);
    });

    effect(() => {
      const light = this.isLight();
      this.doc.documentElement.classList.toggle('light', light);
      const meta = this.doc.querySelector<HTMLMetaElement>('meta[name="theme-color"]');
      if (meta) {
        meta.content = light ? THEME_COLOR_LIGHT : THEME_COLOR_DARK;
      }
    });

    // Apply optional global font scale (0.9 / 1 / 1.15) to root rem basis.
    effect(() => {
      const raw = this.store.settings().fontScale;
      const scale = raw === 0.9 || raw === 1.15 ? raw : 1;
      this.doc.documentElement.style.fontSize = `${Math.round(scale * 100)}%`;
    });

    // Follow the signed-in account's theme across devices; guests keep theirs per device.
    effect(() => {
      if (!this.store.ready()) {
        return;
      }
      const s = this.store.settings();
      if (!s.account) {
        this.lastAccountTheme = null;
        return;
      }
      if (isThemeSetting(s.theme) && s.theme !== this.lastAccountTheme) {
        this.lastAccountTheme = s.theme;
        this.setting.set(s.theme);
        writeStoredSetting(s.theme);
      }
    });
  }

  set(theme: ThemeSetting): void {
    this.setting.set(theme);
    writeStoredSetting(theme);
    if (this.store.settings().account) {
      this.lastAccountTheme = theme;
      void this.store.setSetting('theme', theme);
    }
  }
}
