import { DOCUMENT } from '@angular/common';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import { Settings } from './models';
import { ThemeService } from './theme.service';

const ACCOUNT = { userId: 'u1', email: 'a@b.com', roles: [], mustChangePassword: false, sessionExpired: false };

class FakeStore {
  readonly ready = signal(false);
  readonly settings = signal<Settings>({ ...DEFAULT_SETTINGS });
  setSetting = vi.fn(async <K extends keyof Settings>(key: K, value: Settings[K]) => {
    this.settings.update(s => ({ ...s, [key]: value }));
  });
}

describe('ThemeService', () => {
  let store: FakeStore;

  beforeEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove('light');
    store = new FakeStore();
    TestBed.configureTestingModule({
      providers: [{ provide: LocalStore, useValue: store }],
    });
  });

  afterEach(() => {
    localStorage.clear();
    document.documentElement.classList.remove('light');
  });

  it('defaults to light when nothing is saved in localStorage', () => {
    const doc = TestBed.inject(DOCUMENT);
    const theme = TestBed.inject(ThemeService);
    TestBed.flushEffects();

    expect(theme.setting()).toBe('light');
    expect(theme.isLight()).toBe(true);
    expect(doc.documentElement.classList.contains('light')).toBe(true);
  });

  it('respects saved dark choice and keeps guest changes on the device only', () => {
    localStorage.setItem('rf.theme', 'dark');
    store.ready.set(true);

    const doc = TestBed.inject(DOCUMENT);
    const theme = TestBed.inject(ThemeService);
    TestBed.flushEffects();

    expect(theme.setting()).toBe('dark');
    expect(theme.isLight()).toBe(false);
    expect(doc.documentElement.classList.contains('light')).toBe(false);

    theme.set('light');
    TestBed.flushEffects();
    expect(localStorage.getItem('rf.theme')).toBe('light');
    expect(store.setSetting).not.toHaveBeenCalled();
  });

  it('applies the signed-in account theme and saves local changes back to settings', () => {
    const theme = TestBed.inject(ThemeService);
    store.settings.set({ ...DEFAULT_SETTINGS, account: ACCOUNT, theme: 'dark' });
    store.ready.set(true);
    TestBed.flushEffects();

    expect(theme.setting()).toBe('dark');
    expect(localStorage.getItem('rf.theme')).toBe('dark');

    theme.set('light');
    TestBed.flushEffects();
    expect(store.setSetting).toHaveBeenCalledWith('theme', 'light');
    expect(localStorage.getItem('rf.theme')).toBe('light');

    // A later sync from another device pushes a new theme.
    store.settings.set({ ...DEFAULT_SETTINGS, account: ACCOUNT, theme: 'dark' });
    TestBed.flushEffects();
    expect(theme.setting()).toBe('dark');
    expect(localStorage.getItem('rf.theme')).toBe('dark');
  });
});
