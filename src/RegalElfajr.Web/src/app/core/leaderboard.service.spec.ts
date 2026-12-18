import { signal } from '@angular/core';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LeaderboardService, MAX_CACHED_BOARDS } from './leaderboard.service';
import { ACCOUNT_DATA_RESET, DEFAULT_SETTINGS, LocalStore } from './local-store.service';
import type { Leaderboard, MonthRef, MyRanks, Settings } from './models';

const account = { userId: 'u1', email: 'a@b.com', roles: [], mustChangePassword: false, sessionExpired: false };
const month7: MonthRef = { hy: 1448, hm: 7 };

function makeBoard(hy = 1448, hm = 7, scope: 'global' | 'group' = 'global', gid: string | null = null): Leaderboard {
  return {
    month: {
      hy,
      hm,
      from: '2026-12-10',
      to: '2027-01-08',
      status: 'live',
      finalizesAt: '2027-01-10T00:30:00+02:00',
      finalizedAt: null,
    },
    scope,
    group: gid ? { id: gid, name: 'مسجد النور' } : null,
    topN: scope === 'global' ? 100 : 10,
    rankedCount: 1,
    memberCount: gid ? 4 : null,
    items: [{ rank: 1, displayName: 'أبو بكر', avatarKey: 'av1', fajrMosqueDays: 5, isMe: true }],
    me: { rank: 1, fajrMosqueDays: 5, points: 50, longestStreak: 5, hidden: false },
  };
}

function makeMine(): MyRanks {
  return {
    month: makeBoard().month,
    hidden: false,
    global: { rank: 1, fajrMosqueDays: 5 },
    groups: [{ groupId: 'g1', rank: 1, memberCount: 4, fajrMosqueDays: 5 }],
    honor: null,
  };
}

class FakeStore {
  readonly settings = signal<Settings>({ ...DEFAULT_SETTINGS });
  readonly ready = signal(true);
  readonly loaded = Promise.resolve();
  setSettings = async (patch: Partial<Settings>) => this.settings.update(s => ({ ...s, ...patch }));
}

describe('LeaderboardService', () => {
  let store: FakeStore;
  let http: HttpTestingController;
  let service: LeaderboardService;

  beforeEach(() => {
    store = new FakeStore();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: LocalStore, useValue: store }],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(LeaderboardService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http.verify();
  });

  const signIn = () => store.settings.update(s => ({ ...s, account }));

  it('makes zero HTTP requests for a guest or expired session', async () => {
    expect((await service.refreshBoard({ kind: 'global' }, month7)).ok).toBe(false);
    expect((await service.refreshMine()).ok).toBe(false);
    http.expectNone(() => true);

    store.settings.update(s => ({ ...s, account: { ...account, sessionExpired: true } }));
    expect((await service.refreshBoard({ kind: 'group', id: 'g1' }, month7)).ok).toBe(false);
    http.expectNone(() => true);
  });

  it('uses fresh cache without a network request unless force is true', async () => {
    signIn();
    const p1 = service.refreshBoard({ kind: 'global' }, month7);
    (await waitFor(http, '/api/leaderboard?hy=1448&hm=7')).flush(makeBoard());
    expect((await p1).ok).toBe(true);
    expect(service.board({ kind: 'global' }, month7)()?.data.rankedCount).toBe(1);

    // Fresh cache -> no HTTP call.
    expect((await service.refreshBoard({ kind: 'global' }, month7)).ok).toBe(true);
    http.expectNone(() => true);

    // force = true -> calls server again.
    const p2 = service.refreshBoard({ kind: 'global' }, month7, true);
    (await waitFor(http, '/api/leaderboard?hy=1448&hm=7')).flush(makeBoard());
    await p2;
  });

  it('uses the right group endpoint and query params for ?hy=&hm=', async () => {
    signIn();
    const p = service.refreshBoard({ kind: 'group', id: 'g-1' }, { hy: 1448, hm: 8 });
    const req = await waitFor(http, '/api/groups/g-1/leaderboard?hy=1448&hm=8');
    expect(req.request.method).toBe('GET');
    req.flush(makeBoard(1448, 8, 'group', 'g-1'));
    expect((await p).ok).toBe(true);

    const mineP = service.refreshMine();
    (await waitFor(http, '/api/leaderboard/me')).flush(makeMine());
    const mineRes = await mineP;
    expect(mineRes.ok).toBe(true);
    expect(service.myRanks()?.global?.rank).toBe(1);
  });

  it('prunes leaderboardCache to at most 6 oldest-fetchedAt entries', async () => {
    signIn();
    for (let i = 1; i <= 7; i++) {
      vi.spyOn(Date, 'now').mockReturnValue(i * 1000);
      const ref: MonthRef = { hy: 1448, hm: i };
      const done = service.refreshBoard({ kind: 'global' }, ref, true);
      (await waitFor(http, `/api/leaderboard?hy=1448&hm=${i}`)).flush(makeBoard(1448, i));
      await done;
    }
    const keys = Object.keys(store.settings().leaderboardCache ?? {});
    expect(keys).toHaveLength(MAX_CACHED_BOARDS);
    expect(keys).not.toContain('global:1448-01');
  });

  it('marks session expired on 401 and resets both caches on ACCOUNT_DATA_RESET', async () => {
    signIn();
    const p = service.refreshMine(true);
    (await waitFor(http, '/api/leaderboard/me')).flush(null, { status: 401, statusText: 'Unauthorized' });
    await p;
    expect(store.settings().account?.sessionExpired).toBe(true);
    expect(ACCOUNT_DATA_RESET.leaderboardCache).toBeNull();
    expect(ACCOUNT_DATA_RESET.myRanksCache).toBeNull();
  });
});

async function waitFor(http: HttpTestingController, urlWithParams: string): Promise<TestRequest> {
  let found: TestRequest | undefined;
  await vi.waitFor(() => {
    const matches = http.match(req => req.urlWithParams === urlWithParams);
    if (matches.length === 0) {
      throw new Error(`waiting for ${urlWithParams}`);
    }
    found = matches[0];
  });
  return found!;
}
