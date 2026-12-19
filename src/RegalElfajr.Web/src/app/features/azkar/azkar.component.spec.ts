import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { DEFAULT_SETTINGS, LocalStore } from '../../core/local-store.service';
import type { Settings } from '../../core/models';
import { AzkarComponent, defaultAzkarPeriod } from './azkar.component';

function makeFakeStore(overrides: Partial<Settings> = {}) {
  const settings = signal<Settings>({ ...DEFAULT_SETTINGS, ...overrides });
  return {
    settings: settings.asReadonly(),
    watchLogs: () => signal([]),
    setLog: vi.fn().mockResolvedValue(undefined),
    setSetting: vi.fn(async <K extends keyof Settings>(k: K, v: Settings[K]) => {
      settings.update(s => ({ ...s, [k]: v }));
    }),
  };
}

describe('defaultAzkarPeriod', () => {
  it('picks am in Cairo morning and pm in Cairo evening regardless of UTC time', () => {
    // 04:00 UTC = 06:00 Africa/Cairo -> am
    expect(defaultAzkarPeriod(new Date('2026-06-15T04:00:00Z'), 'Africa/Cairo')).toBe('am');
    // 14:00 UTC = 17:00 Africa/Cairo (summer DST) -> pm
    expect(defaultAzkarPeriod(new Date('2026-06-15T14:00:00Z'), 'Africa/Cairo')).toBe('pm');
    // 23:30 UTC = 01:30 Africa/Cairo -> pm
    expect(defaultAzkarPeriod(new Date('2026-06-15T23:30:00Z'), 'Africa/Cairo')).toBe('pm');
  });
});

describe('AzkarComponent', () => {
  it('switches between morning and evening periods and resets index and count', async () => {
    const store = makeFakeStore();
    await TestBed.configureTestingModule({
      imports: [AzkarComponent],
      providers: [provideRouter([]), { provide: LocalStore, useValue: store }],
    }).compileComponents();

    const fixture = TestBed.createComponent(AzkarComponent);
    const comp = fixture.componentInstance;
    fixture.detectChanges();

    comp.switchPeriod('am');
    fixture.detectChanges();
    expect(comp.period()).toBe('am');
    expect(comp.index()).toBe(0);

    comp.next();
    expect(comp.index()).toBe(1);

    comp.switchPeriod('pm');
    expect(comp.period()).toBe('pm');
    expect(comp.index()).toBe(0);
    expect(comp.count()).toBe(0);
  });

  it('stays on completed zikr when auto-advance is disabled', async () => {
    const store = makeFakeStore({ azkarAutoAdvance: false });
    await TestBed.configureTestingModule({
      imports: [AzkarComponent],
      providers: [provideRouter([]), { provide: LocalStore, useValue: store }],
    }).compileComponents();

    const fixture = TestBed.createComponent(AzkarComponent);
    const comp = fixture.componentInstance;
    comp.switchPeriod('am');
    fixture.detectChanges();

    const firstRepeat = comp.current()!.repeat;
    for (let i = 0; i < firstRepeat; i++) {
      comp.tap();
    }
    expect(comp.index()).toBe(0);
    expect(comp.remaining()).toBe(0);
    expect(comp.isZikrDone()).toBe(true);
  });
});
