import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { InboxService } from './inbox.service';
import { DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import { InboxMessage, InboxResponse, Settings } from './models';

const account = { userId: 'u1', email: 'a@b.com', roles: [], mustChangePassword: false, sessionExpired: false };

function msg(id: number, read = false): InboxMessage {
  return {
    id, kind: 'admin', title: null, body: `رسالة ${id}`, createdAt: '2026-12-16T05:00:00+00:00', fromName: 'أبو يوسف',
    group: null, read,
  };
}

function inbox(...items: InboxMessage[]): InboxResponse {
  return { unread: items.filter(m => !m.read).length, items };
}

class FakeStore {
  readonly settings = signal<Settings>({ ...DEFAULT_SETTINGS });
  readonly ready = signal(true);
  readonly loaded = Promise.resolve();
  setSettings = async (patch: Partial<Settings>) => this.settings.update(s => ({ ...s, ...patch }));
}

describe('InboxService', () => {
  let store: FakeStore;
  let http: HttpTestingController;
  let service: InboxService;

  beforeEach(() => {
    store = new FakeStore();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: LocalStore, useValue: store }],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(InboxService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  const signIn = (patch: Partial<Settings> = {}) => store.settings.update(s => ({ ...s, account, ...patch }));

  it('makes zero requests for a guest', async () => {
    store.settings.update(s => ({ ...s, inboxCache: inbox(msg(1)) }));
    await service.refresh();
    await service.markRead([1]);
    expect(http.match(() => true)).toHaveLength(0);
    expect(store.settings().pendingReads).toEqual([]);
  });

  it('loads the inbox into the cache and counts unread', async () => {
    signIn();
    const done = service.refresh();
    (await waitFor(http, '/api/messages')).flush(inbox(msg(2), msg(1, true)));
    await done;
    expect(store.settings().inboxCache?.items.map(m => m.id)).toEqual([2, 1]);
    expect(service.messages().map(m => m.id)).toEqual([2, 1]);
    expect(service.unread()).toBe(1);
  });

  it('shows the cache offline without calling the server', async () => {
    signIn({ inboxCache: inbox(msg(1)) });
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await service.refresh();
    expect(http.match(() => true)).toHaveLength(0);
    expect(service.unread()).toBe(1);
  });

  it('marks read at once and sends the ids', async () => {
    signIn({ inboxCache: inbox(msg(2), msg(1)) });
    const done = service.markRead([2]);
    const req = await waitFor(http, '/api/messages/read');
    // Already read on the device while the call is still out.
    expect(service.unread()).toBe(1);
    expect(req.request.body).toEqual({ ids: [2] });
    req.flush(null, { status: 204, statusText: 'No Content' });
    await done;
    expect(store.settings().pendingReads).toEqual([]);
    expect(store.settings().inboxCache?.items.find(m => m.id === 2)?.read).toBe(true);
  });

  it('ignores ids that are unknown or already read', async () => {
    signIn({ inboxCache: inbox(msg(2, true)) });
    await service.markRead([2, 99]);
    expect(http.match(() => true)).toHaveLength(0);
    expect(store.settings().pendingReads).toEqual([]);
  });

  it('queues reads offline, then flushes them first on the next refresh', async () => {
    signIn({ inboxCache: inbox(msg(2), msg(1)) });
    const offline = vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await service.markRead([2, 1]);
    expect(http.match(() => true)).toHaveLength(0);
    expect(store.settings().pendingReads).toEqual([2, 1]);
    expect(service.unread()).toBe(0);

    offline.mockReturnValue(true);
    const done = service.refresh();
    const read = await waitFor(http, '/api/messages/read');
    expect(read.request.body).toEqual({ ids: [2, 1] });
    expect(http.match(r => r.url === '/api/messages')).toHaveLength(0);
    read.flush(null, { status: 204, statusText: 'No Content' });
    (await waitFor(http, '/api/messages')).flush(inbox(msg(2, true), msg(1, true)));
    await done;
    expect(store.settings().pendingReads).toEqual([]);
  });

  it('keeps the pending ids when the read call fails, and still counts them as read', async () => {
    signIn({ inboxCache: inbox(msg(2), msg(1)) });
    const done = service.markRead([2]);
    (await waitFor(http, '/api/messages/read')).flush(null, { status: 500, statusText: 'x' });
    await done;
    expect(store.settings().pendingReads).toEqual([2]);

    // The refresh retries the flush (fails again), then the server answer still says unread: pending wins.
    const refresh = service.refresh();
    (await waitFor(http, '/api/messages/read')).flush(null, { status: 500, statusText: 'x' });
    (await waitFor(http, '/api/messages')).flush(inbox(msg(2), msg(1)));
    await refresh;
    expect(store.settings().pendingReads).toEqual([2]);
    expect(service.messages().find(m => m.id === 2)?.read).toBe(true);
    expect(service.unread()).toBe(1);
  });

  it('sends pending reads in batches of 100', async () => {
    const items = Array.from({ length: 150 }, (_, i) => msg(i + 1));
    signIn({ inboxCache: inbox(...items) });
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await service.markRead(items.map(m => m.id));
    vi.restoreAllMocks();

    const done = service.refresh();
    const first = await waitFor(http, '/api/messages/read');
    expect(first.request.body.ids).toHaveLength(100);
    first.flush(null, { status: 204, statusText: 'No Content' });
    const second = await waitFor(http, '/api/messages/read');
    expect(second.request.body.ids).toHaveLength(50);
    second.flush(null, { status: 204, statusText: 'No Content' });
    (await waitFor(http, '/api/messages')).flush(inbox());
    await done;
    expect(store.settings().pendingReads).toEqual([]);
  });

  it('marks the session expired on 401', async () => {
    signIn();
    const done = service.refresh();
    (await waitFor(http, '/api/messages')).flush(null, { status: 401, statusText: 'Unauthorized' });
    await done;
    expect(store.settings().account?.sessionExpired).toBe(true);
    await service.refresh();
    expect(http.match(() => true)).toHaveLength(0);
  });

  it('runs one refresh at a time', async () => {
    signIn();
    const a = service.refresh();
    const b = service.refresh();
    (await waitFor(http, '/api/messages')).flush(inbox());
    await Promise.all([a, b]);
    expect(http.match(r => r.url === '/api/messages')).toHaveLength(0);
  });
});

async function waitFor(http: HttpTestingController, url: string): Promise<TestRequest> {
  let found: TestRequest | undefined;
  await vi.waitFor(() => {
    const matches = http.match(r => r.url === url);
    if (matches.length === 0) {
      throw new Error(`no request to ${url} yet`);
    }
    found = matches[0];
  });
  return found!;
}
