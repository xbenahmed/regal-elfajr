import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { ClockService } from './clock.service';
import { InstallPromptService, isIosNonSafari, type BeforeInstallPromptEvent } from './install-prompt.service';
import { DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import { Settings } from './models';

function fakePrompt(outcome: 'accepted' | 'dismissed'): {
  event: BeforeInstallPromptEvent;
  promptSpy: ReturnType<typeof vi.fn>;
} {
  const promptSpy = vi.fn().mockResolvedValue(undefined);
  const ev = new Event('beforeinstallprompt', { cancelable: true }) as BeforeInstallPromptEvent;
  Object.defineProperty(ev, 'prompt', { value: promptSpy });
  Object.defineProperty(ev, 'userChoice', { value: Promise.resolve({ outcome }) });
  return { event: ev, promptSpy };
}

describe('InstallPromptService', () => {
  function setup(initial?: Partial<Settings>) {
    const settingsSignal = signal<Settings>({ ...DEFAULT_SETTINGS, ...initial });
    const setSetting = vi.fn(async <K extends keyof Settings>(key: K, value: Settings[K]) => {
      settingsSignal.update(s => ({ ...s, [key]: value }));
    });
    TestBed.configureTestingModule({
      providers: [
        { provide: LocalStore, useValue: { ready: signal(true), settings: settingsSignal, setSetting } },
        { provide: ClockService, useValue: { now: () => new Date('2026-12-18T12:00:00Z') } },
      ],
    });
    return { service: TestBed.inject(InstallPromptService), setSetting, settingsSignal };
  }

  it('captures beforeinstallprompt and hides after accepted install', async () => {
    const { service } = setup();
    expect(service.canInstall()).toBe(false);
    expect(service.cardVisible()).toBe(false);

    const { event, promptSpy } = fakePrompt('accepted');
    window.dispatchEvent(event);
    expect(event.defaultPrevented).toBe(true);
    expect(service.canInstall()).toBe(true);
    expect(service.cardVisible()).toBe(true);

    const outcome = await service.install();
    expect(promptSpy).toHaveBeenCalledTimes(1);
    expect(outcome).toBe('accepted');
    expect(service.canInstall()).toBe(false);
    expect(service.cardVisible()).toBe(false);
  });

  it('remembers dismissal on the device via installCardDismissedAt', async () => {
    const { service, setSetting } = setup();
    window.dispatchEvent(fakePrompt('dismissed').event);
    expect(service.cardVisible()).toBe(true);

    await service.dismiss();
    expect(setSetting).toHaveBeenCalledWith('installCardDismissedAt', '2026-12-18T12:00:00.000Z');
    expect(service.cardVisible()).toBe(false);
    expect(service.canInstall()).toBe(true);
  });

  it('hides card immediately when already dismissed earlier', () => {
    const { service } = setup({ installCardDismissedAt: '2026-12-18T10:00:00.000Z' });
    window.dispatchEvent(fakePrompt('dismissed').event);
    expect(service.canInstall()).toBe(true);
    expect(service.cardVisible()).toBe(false);
  });

  it('clears deferred prompt when appinstalled fires', () => {
    const { service } = setup();
    window.dispatchEvent(fakePrompt('dismissed').event);
    expect(service.canInstall()).toBe(true);

    window.dispatchEvent(new Event('appinstalled'));
    expect(service.canInstall()).toBe(false);
    expect(service.cardVisible()).toBe(false);
  });

  it('shows install row even without beforeinstallprompt and opens manual sheet', async () => {
    const { service } = setup();
    expect(service.showInstallRow()).toBe(true);
    const outcome = await service.install();
    expect(outcome).toBe('unavailable');
    expect(service.sheetMode()).toBe('manual');
    service.closeSheet();
    expect(service.sheetMode()).toBeNull();
  });

  it('detects non-Safari iOS browsers correctly (CriOS, FxiOS, EdgiOS, in-app)', () => {
    expect(isIosNonSafari('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) CriOS/130.0 Mobile/15E148 Safari/604.1')).toBe(true);
    expect(isIosNonSafari('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) FxiOS/130.0 Mobile/15E148 Safari/605.1.15')).toBe(true);
    expect(isIosNonSafari('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) EdgiOS/130.0')).toBe(true);
    expect(isIosNonSafari('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) FBAV/450.0')).toBe(true);
    expect(isIosNonSafari('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1')).toBe(false);
  });
});
