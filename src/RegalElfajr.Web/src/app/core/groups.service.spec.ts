import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService } from './auth.service';
import { GroupsService } from './groups.service';
import { InboxService } from './inbox.service';
import { ACCOUNT_DATA_RESET, DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import { MyGroup, Settings } from './models';

const account = { userId: 'u1', email: 'a@b.com', roles: [], mustChangePassword: false, sessionExpired: false };

function group(id: string, name = `مجموعة ${id}`): MyGroup {
  return {
    id, name, kind: 'mosque', place: null, inviteCode: 'NOOR-7K2MQ', memberCount: 3, admins: ['أبو يوسف'],
    fajrMosqueToday: 1, joinedAt: '2026-12-16T05:00:00+00:00', isAdmin: false,
  };
}

class FakeStore {
  readonly settings = signal<Settings>({ ...DEFAULT_SETTINGS });
  readonly ready = signal(true);
  readonly loaded = Promise.resolve();
  setSettings = async (patch: Partial<Settings>) => this.settings.update(s => ({ ...s, ...patch }));
}

class FakeInbox {
  refreshed = 0;
  refresh = async () => {
    this.refreshed++;
  };
}

class FakeAuth {
  refreshed = 0;
  refreshSession = async () => {
    this.refreshed++;
  };
}

describe('GroupsService', () => {
  let store: FakeStore;
  let inbox: FakeInbox;
  let auth: FakeAuth;
  let http: HttpTestingController;
  let service: GroupsService;

  beforeEach(() => {
    store = new FakeStore();
    inbox = new FakeInbox();
    auth = new FakeAuth();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: LocalStore, useValue: store },
        { provide: InboxService, useValue: inbox },
        { provide: AuthService, useValue: auth },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(GroupsService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  const signIn = () => store.settings.update(s => ({ ...s, account }));

  it('makes zero requests for a guest', async () => {
    await service.refresh();
    expect(await service.preview('NOOR-7K2MQ')).toEqual({ ok: false, error: 'error' });
    expect(await service.create({ name: 'شلة', kind: 'friends', place: null })).toEqual({ ok: false, error: 'error' });
    expect(await service.join('NOOR-7K2MQ')).toEqual({ ok: false, error: 'error' });
    expect(await service.leave('g1')).toEqual({ ok: false, error: 'error' });
    expect(http.match(() => true)).toHaveLength(0);
    expect(inbox.refreshed).toBe(0);
  });

  it('creates a group, updates cache, and refreshes auth roles', async () => {
    signIn();
    const created = { ...group('g-new', 'شلة الفجر'), kind: 'friends' as const, isAdmin: true };
    const done = service.create({ name: 'شلة الفجر', kind: 'friends', place: 'المعادي' });
    const req = await waitFor(http, '/api/groups');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'شلة الفجر', kind: 'friends', place: 'المعادي' });
    req.flush(created, { status: 201, statusText: 'Created' });
    const res = await done;
    expect(res).toEqual({ ok: true, value: created });
    expect(service.groups().map(g => g.id)).toEqual(['g-new']);
    expect(auth.refreshed).toBe(1);
    expect(inbox.refreshed).toBe(1);
  });

  it('maps group_create_limit on create', async () => {
    signIn();
    const done = service.create({ name: 'الرابعة', kind: 'friends', place: null });
    (await waitFor(http, '/api/groups')).flush({ code: 'group_create_limit' }, { status: 400, statusText: 'Bad Request' });
    expect(await done).toEqual({ ok: false, error: 'group_create_limit' });
    expect(auth.refreshed).toBe(0);
  });

  it('loads «mine» into the cache and the signal', async () => {
    signIn();
    const done = service.refresh();
    (await waitFor(http, '/api/groups/mine')).flush({ items: [group('g1')] });
    await done;
    expect(store.settings().groupsCache).toEqual([group('g1')]);
    expect(service.groups().map(g => g.id)).toEqual(['g1']);
    expect(service.loading()).toBe(false);
  });

  it('shows the cache offline without calling the server', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1')] }));
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    await service.refresh();
    expect(http.match(() => true)).toHaveLength(0);
    expect(service.groups().map(g => g.id)).toEqual(['g1']);
  });

  it('keeps the cache when the refresh fails', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1')] }));
    const done = service.refresh();
    (await waitFor(http, '/api/groups/mine')).flush(null, { status: 500, statusText: 'Server Error' });
    await done;
    expect(service.groups().map(g => g.id)).toEqual(['g1']);
  });

  it('marks the session expired on 401', async () => {
    signIn();
    const done = service.refresh();
    (await waitFor(http, '/api/groups/mine')).flush(null, { status: 401, statusText: 'Unauthorized' });
    await done;
    expect(store.settings().account?.sessionExpired).toBe(true);
    await service.refresh();
    expect(http.match(() => true)).toHaveLength(0);
  });

  it('sends the preview code as a query parameter', async () => {
    signIn();
    const done = service.preview('NOOR-7K2MQ');
    const req = await waitFor(http, '/api/groups/preview');
    expect(req.request.params.get('code')).toBe('NOOR-7K2MQ');
    req.flush({ name: 'النور', kind: 'mosque', place: null, memberCount: 3, admins: [], alreadyMember: false });
    const result = await done;
    expect(result.ok && result.value.name).toBe('النور');
  });

  it('maps the join error codes', async () => {
    signIn();
    const cases: [number, { code: string } | null, string][] = [
      [404, { code: 'invalid_code' }, 'invalid_code'],
      [400, { code: 'too_many_groups' }, 'too_many_groups'],
      [429, { code: 'rate_limited' }, 'rate_limited'],
      [500, null, 'error'],
    ];
    for (const [status, body, error] of cases) {
      const done = service.join('NOOR-7K2MQ');
      const req = await waitFor(http, '/api/groups/join');
      expect(req.request.body).toEqual({ code: 'NOOR-7K2MQ' });
      req.flush(body, { status, statusText: 'x' });
      expect(await done).toEqual({ ok: false, error });
    }
    const offline = service.join('NOOR-7K2MQ');
    (await waitFor(http, '/api/groups/join')).error(new ProgressEvent('error'), { status: 0 });
    expect(await offline).toEqual({ ok: false, error: 'offline' });
    expect(inbox.refreshed).toBe(0);
  });

  it('needs the network to join or leave', async () => {
    signIn();
    vi.spyOn(navigator, 'onLine', 'get').mockReturnValue(false);
    expect(await service.join('NOOR-7K2MQ')).toEqual({ ok: false, error: 'offline' });
    expect(await service.leave('g1')).toEqual({ ok: false, error: 'offline' });
    expect(http.match(() => true)).toHaveLength(0);
  });

  it('adds the joined group at once, then reloads «mine» and the inbox', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1')] }));
    const done = service.join('NOOR-7K2MQ');
    (await waitFor(http, '/api/groups/join')).flush(group('g2'));
    const result = await done;
    expect(result.ok).toBe(true);
    expect(service.groups().map(g => g.id)).toEqual(['g1', 'g2']);
    expect(inbox.refreshed).toBe(1);
    (await waitFor(http, '/api/groups/mine')).flush({ items: [group('g1'), group('g2')] });
  });

  it('does not duplicate a group joined twice', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1', 'قديم')] }));
    const done = service.join('NOOR-7K2MQ');
    (await waitFor(http, '/api/groups/join')).flush(group('g1', 'جديد'));
    await done;
    expect(service.groups().map(g => g.name)).toEqual(['جديد']);
  });

  it('drops the group from groups() after a successful leave', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1'), group('g2')] }));
    const done = service.leave('g1');
    const req = await waitFor(http, '/api/groups/g1/membership');
    expect(req.request.method).toBe('DELETE');
    req.flush(null, { status: 204, statusText: 'No Content' });
    expect(await done).toEqual({ ok: true, value: undefined });
    expect(service.groups().map(g => g.id)).toEqual(['g2']);
    expect(inbox.refreshed).toBe(1);
  });

  it('keeps the group when leaving fails', async () => {
    signIn();
    store.settings.update(s => ({ ...s, groupsCache: [group('g1')] }));
    const done = service.leave('g1');
    (await waitFor(http, '/api/groups/g1/membership')).flush(null, { status: 500, statusText: 'x' });
    expect(await done).toEqual({ ok: false, error: 'error' });
    expect(service.groups().map(g => g.id)).toEqual(['g1']);
  });
});

describe('ACCOUNT_DATA_RESET (clearAccountData)', () => {
  it('wipes the group and inbox caches, pending reads and the pending join code', () => {
    expect(ACCOUNT_DATA_RESET).toMatchObject({
      account: null,
      groupsCache: null,
      inboxCache: null,
      pendingReads: [],
      pendingJoinCode: null,
    });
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
