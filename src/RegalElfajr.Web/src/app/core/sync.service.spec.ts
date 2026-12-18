import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ACCOUNT_DATA_RESET, DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import { DailyLog, Settings, SyncResponse } from './models';
import { SyncService } from './sync.service';

const account = { userId: 'u1', email: 'a@b.com', roles: [], mustChangePassword: false, sessionExpired: false };

function row(habitKey: DailyLog['habitKey'], value: number, synced: 0 | 1 = 0): DailyLog {
  return { date: '2026-12-16', habitKey, value, updatedAt: '2026-12-16T10:00:00.000Z', synced };
}

function reply(patch: Partial<SyncResponse> = {}): SyncResponse {
  return { cursor: '3', hasMore: false, profileRejected: false, profile: null, logs: [], rejected: [], ...patch };
}

class FakeStore {
  readonly settings = signal<Settings>({ ...DEFAULT_SETTINGS });
  readonly logsVersion = signal(0);
  readonly ready = signal(true);
  readonly loaded = Promise.resolve();
  unsynced: DailyLog[] = [];
  applied: { pushed: readonly DailyLog[]; response: SyncResponse }[] = [];
  unsyncedLogs = async (limit: number) => this.unsynced.slice(0, limit);
  countUnsynced = async () => this.unsynced.length;
  applySync = async (pushed: readonly DailyLog[], response: SyncResponse) => {
    this.applied.push({ pushed, response });
    this.unsynced = this.unsynced.filter(u => !pushed.includes(u));
  };
  setSettings = async (patch: Partial<Settings>) => this.settings.update(s => ({ ...s, ...patch }));
}

describe('SyncService', () => {
  let store: FakeStore;
  let http: HttpTestingController;
  let service: SyncService;

  beforeEach(() => {
    store = new FakeStore();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: LocalStore, useValue: store }],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(SyncService);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('makes no request for a guest', async () => {
    store.unsynced = [row('fajr', 2)];
    await service.syncNow();
    http.expectNone('/api/sync');
  });

  it('pushes unsynced rows with the cursor, then stores the answer', async () => {
    store.settings.update(s => ({ ...s, account, syncCursor: '1' }));
    store.unsynced = [row('fajr', 2)];
    const done = service.syncNow();
    const req = await waitForRequest(http);
    expect(req.request.body.cursor).toBe('1');
    expect(req.request.body.logs).toEqual([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: '2026-12-16T10:00:00.000Z' }]);
    req.flush(reply({ cursor: '2' }));
    await done;
    expect(store.applied).toHaveLength(1);
    expect(store.unsynced).toEqual([]);
  });

  it('keeps pulling while the server says hasMore', async () => {
    store.settings.update(s => ({ ...s, account }));
    const done = service.syncNow();
    const first = await waitForRequest(http);
    expect(first.request.body.cursor).toBeNull();
    first.flush(reply({ cursor: '2', hasMore: true }));
    const second = await waitForRequest(http);
    second.flush(reply({ cursor: '3' }));
    await done;
    expect(store.applied.map(a => a.response.cursor)).toEqual(['2', '3']);
    expect(service.status()).toBe('idle');
  });

  it('marks the session expired on 401 and keeps the data', async () => {
    store.settings.update(s => ({ ...s, account }));
    store.unsynced = [row('fajr', 2)];
    const done = service.syncNow();
    (await waitForRequest(http)).flush({}, { status: 401, statusText: 'Unauthorized' });
    await done;
    expect(store.settings().account?.sessionExpired).toBe(true);
    expect(store.unsynced).toHaveLength(1);
    // And it does not call again while expired.
    await service.syncNow();
    http.expectNone('/api/sync');
  });

  it('reports offline and retries later on a network error', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
    store.settings.update(s => ({ ...s, account }));
    const done = service.syncNow();
    (await waitForRequest(http)).error(new ProgressEvent('error'), { status: 0 });
    await done;
    expect(service.status()).toBe('offline');
    await vi.advanceTimersByTimeAsync(5_000);
    expect(await waitForRequest(http)).toBeTruthy();
  });

  it('applies valid hijriOffset from server, ignores invalid/missing, and keeps it on reset', async () => {
    store.settings.update(s => ({ ...s, account }));

    const run1 = service.syncNow();
    (await waitForRequest(http)).flush(reply({ hijriOffset: 1 }));
    await run1;
    expect(store.settings().hijriOffset).toBe(1);

    const run2 = service.syncNow();
    (await waitForRequest(http)).flush(reply());
    await run2;
    expect(store.settings().hijriOffset).toBe(1);

    const run3 = service.syncNow();
    (await waitForRequest(http)).flush(reply({ hijriOffset: 5 }));
    await run3;
    expect(store.settings().hijriOffset).toBe(1);

    expect('hijriOffset' in ACCOUNT_DATA_RESET).toBe(false);
  });
});

async function waitForRequest(http: HttpTestingController) {
  let found: ReturnType<HttpTestingController['expectOne']> | undefined;
  await vi.waitFor(() => {
    const matches = http.match('/api/sync');
    if (matches.length === 0) {
      throw new Error('no request yet');
    }
    found = matches[0];
  });
  return found!;
}
