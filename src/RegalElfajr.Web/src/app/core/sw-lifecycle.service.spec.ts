import { Subject } from 'rxjs';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { SwUpdate, UnrecoverableStateEvent, VersionEvent } from '@angular/service-worker';
import { vi } from 'vitest';
import { SW_CONTAINER, SW_IS_DEV_MODE, SW_NAVIGATE, SwLifecycleService } from './sw-lifecycle.service';

describe('SwLifecycleService', () => {
  it('unregisters stale service workers in dev mode', async () => {
    const unregister = vi.fn().mockResolvedValue(true);
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: SW_IS_DEV_MODE, useValue: true },
        { provide: SW_NAVIGATE, useValue: vi.fn() },
        {
          provide: SW_CONTAINER,
          useValue: { getRegistrations: vi.fn().mockResolvedValue([{ unregister } as unknown as ServiceWorkerRegistration]) },
        },
      ],
    });

    TestBed.inject(SwLifecycleService);
    await Promise.resolve();
    await Promise.resolve();
    expect(unregister).toHaveBeenCalledTimes(1);
  });

  it('reloads on unrecoverable SW state', () => {
    const unrecoverable = new Subject<UnrecoverableStateEvent>();
    const versionUpdates = new Subject<VersionEvent>();
    const navigate = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: SW_IS_DEV_MODE, useValue: false },
        { provide: SW_NAVIGATE, useValue: navigate },
        { provide: SW_CONTAINER, useValue: null },
        {
          provide: SwUpdate,
          useValue: {
            isEnabled: true,
            unrecoverable,
            versionUpdates,
            activateUpdate: vi.fn().mockResolvedValue(true),
          },
        },
      ],
    });

    TestBed.inject(SwLifecycleService);
    unrecoverable.next({ type: 'UNRECOVERABLE_STATE', reason: 'hash mismatch' });
    expect(navigate).toHaveBeenCalledWith('/');
  });

  it('activates VERSION_READY and hard-navigates on the next route transition', async () => {
    const unrecoverable = new Subject<UnrecoverableStateEvent>();
    const versionUpdates = new Subject<VersionEvent>();
    const activateUpdate = vi.fn().mockResolvedValue(true);
    const navigate = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'start', children: [] }]),
        { provide: SW_IS_DEV_MODE, useValue: false },
        { provide: SW_NAVIGATE, useValue: navigate },
        { provide: SW_CONTAINER, useValue: null },
        {
          provide: SwUpdate,
          useValue: { isEnabled: true, unrecoverable, versionUpdates, activateUpdate },
        },
      ],
    });

    TestBed.inject(SwLifecycleService);
    versionUpdates.next({
      type: 'VERSION_READY',
      currentVersion: { hash: 'old' },
      latestVersion: { hash: 'new' },
    });

    expect(activateUpdate).toHaveBeenCalledTimes(1);
    expect(navigate).not.toHaveBeenCalled();

    await TestBed.inject(Router).navigateByUrl('/start');
    expect(navigate).toHaveBeenCalledWith('/start');
  });
});
