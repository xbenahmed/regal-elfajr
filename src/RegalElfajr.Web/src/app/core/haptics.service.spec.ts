import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { HapticsService } from './haptics.service';
import { DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import type { Settings } from './models';

describe('HapticsService', () => {
  const originalVibrate = navigator.vibrate;

  afterEach(() => {
    Object.defineProperty(navigator, 'vibrate', {
      configurable: true,
      writable: true,
      value: originalVibrate,
    });
  });

  it('vibrates when supported and enabled, and stays silent when disabled', () => {
    const vibrate = vi.fn().mockReturnValue(true);
    Object.defineProperty(navigator, 'vibrate', {
      configurable: true,
      writable: true,
      value: vibrate,
    });

    const settings = signal<Settings>({ ...DEFAULT_SETTINGS, hapticsEnabled: true });
    TestBed.configureTestingModule({
      providers: [{ provide: LocalStore, useValue: { settings: settings.asReadonly() } }],
    });
    const haptics = TestBed.inject(HapticsService);

    haptics.tap();
    expect(vibrate).toHaveBeenCalledWith(10);

    vibrate.mockClear();
    settings.update(s => ({ ...s, hapticsEnabled: false }));
    haptics.tap();
    expect(vibrate).not.toHaveBeenCalled();
  });
});
