import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminApiService } from './admin-api.service';
import type { DateRange } from './admin.models';

const range: DateRange = { from: '2026-12-01', to: '2026-12-16' };

describe('AdminApiService', () => {
  let http: HttpTestingController;
  let api: AdminApiService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    api = TestBed.inject(AdminApiService);
  });

  afterEach(() => http.verify());

  it('sends no groupId for the "all" scope', async () => {
    const done = api.overview('all', range);
    const req = http.expectOne(r => r.url === '/api/admin/overview');
    expect(req.request.params.has('groupId')).toBe(false);
    expect(req.request.params.get('from')).toBe('2026-12-01');
    expect(req.request.params.get('to')).toBe('2026-12-16');
    req.flush({});
    expect((await done).ok).toBe(true);
  });

  it('sends groupId=none and a group id as they are', async () => {
    const none = api.inactive('none');
    const r1 = http.expectOne(r => r.url === '/api/admin/inactive');
    expect(r1.request.params.get('groupId')).toBe('none');
    expect(r1.request.params.get('days')).toBe('3');
    r1.flush({ items: [], total: 0 });
    await none;

    const group = api.sentMessages('g-1', 2);
    const r2 = http.expectOne(r => r.url === '/api/admin/messages');
    expect(r2.request.params.get('groupId')).toBe('g-1');
    expect(r2.request.params.get('page')).toBe('2');
    r2.flush({ items: [], total: 0, page: 2, pageSize: 30 });
    await group;
  });

  it('builds the users query: trimmed q, no status for "all", no page 1', async () => {
    const done = api.users('all', { q: '  أحمد ', status: 'all', range, page: 1 });
    const req = http.expectOne(r => r.url === '/api/admin/users');
    expect(req.request.params.get('q')).toBe('أحمد');
    expect(req.request.params.has('status')).toBe(false);
    expect(req.request.params.has('page')).toBe(false);
    expect(req.request.params.keys().sort()).toEqual(['from', 'q', 'to']);
    req.flush({ items: [], total: 0, page: 1, pageSize: 50 });
    await done;

    const stopped = api.users('g-1', { q: '   ', status: 'stopped', range, page: 3 });
    const r2 = http.expectOne(r => r.url === '/api/admin/users');
    expect(r2.request.params.has('q')).toBe(false);
    expect(r2.request.params.get('status')).toBe('stopped');
    expect(r2.request.params.get('page')).toBe('3');
    r2.flush({ items: [], total: 0, page: 3, pageSize: 50 });
    await stopped;
  });

  it('maps a 403 out_of_scope to its code', async () => {
    const done = api.overview('g-other', range);
    http
      .expectOne(r => r.url === '/api/admin/overview')
      .flush({ code: 'out_of_scope' }, { status: 403, statusText: 'Forbidden' });
    expect(await done).toEqual({ ok: false, error: 'out_of_scope' });
  });

  it('maps a 403 without a code (policy failure) to out_of_scope', async () => {
    const done = api.me();
    http.expectOne('/api/admin/me').flush(null, { status: 403, statusText: 'Forbidden' });
    expect(await done).toEqual({ ok: false, error: 'out_of_scope' });
  });

  it('maps status 0 to offline', async () => {
    const done = api.me();
    http.expectOne('/api/admin/me').error(new ProgressEvent('error'), { status: 0 });
    expect(await done).toEqual({ ok: false, error: 'offline' });
  });

  it('maps known codes like user_not_found and unknown failures to error', async () => {
    const add = api.addAdmin({ email: 'x@y.com', displayName: null, groupIds: [] });
    const req = http.expectOne('/api/admin/admins');
    expect(req.request.method).toBe('POST');
    req.flush({ code: 'user_not_found' }, { status: 404, statusText: 'Not Found' });
    expect(await add).toEqual({ ok: false, error: 'user_not_found' });

    const report = api.report('u 1', range);
    http
      .expectOne(r => r.url === '/api/admin/users/u%201/report')
      .flush(null, { status: 500, statusText: 'Server Error' });
    expect(await report).toEqual({ ok: false, error: 'error' });
  });

  it('posts the write routes to the contract paths', async () => {
    const reset = api.resetPassword('u1');
    const r1 = http.expectOne('/api/admin/users/u1/reset-password');
    expect(r1.request.method).toBe('POST');
    r1.flush({ temporaryPassword: 'Tmp-123456' });
    expect(await reset).toEqual({ ok: true, value: { temporaryPassword: 'Tmp-123456' } });

    const assign = api.setAdminGroups('a1', ['g1']);
    const r2 = http.expectOne('/api/admin/admins/a1/groups');
    expect(r2.request.method).toBe('PUT');
    expect(r2.request.body).toEqual({ groupIds: ['g1'] });
    r2.flush({ admin: {} });
    await assign;

    const demote = api.demoteAdmin('a1');
    const r3 = http.expectOne('/api/admin/admins/a1');
    expect(r3.request.method).toBe('DELETE');
    r3.flush(null, { status: 204, statusText: 'No Content' });
    expect((await demote).ok).toBe(true);

    const delGroup = api.deleteGroup('g1');
    const r4 = http.expectOne('/api/admin/groups/g1');
    expect(r4.request.method).toBe('DELETE');
    r4.flush(null, { status: 204, statusText: 'No Content' });
    expect((await delGroup).ok).toBe(true);

    const remAdmin = api.removeGroupAdmin('g1', 'u2');
    const r5 = http.expectOne('/api/admin/groups/g1/admins/u2');
    expect(r5.request.method).toBe('DELETE');
    r5.flush(null, { status: 204, statusText: 'No Content' });
    expect((await remAdmin).ok).toBe(true);
  });

  it('calls rankings, sendCongrats, and setHijriOffset with right paths and error mapping', async () => {
    const rGlobal = api.rankings({ hy: 1448, hm: 7 }, 'all');
    const reqG = http.expectOne('/api/admin/rankings/1448/7');
    expect(reqG.request.params.has('groupId')).toBe(false);
    reqG.flush({ items: [] });
    expect((await rGlobal).ok).toBe(true);

    const rGrp = api.rankings({ hy: 1448, hm: 7 }, 'g-1');
    const reqGrp = http.expectOne(r => r.url === '/api/admin/rankings/1448/7');
    expect(reqGrp.request.params.get('groupId')).toBe('g-1');
    reqGrp.flush({ code: 'out_of_scope' }, { status: 403, statusText: 'Forbidden' });
    expect(await rGrp).toEqual({ ok: false, error: 'out_of_scope' });

    const send = api.sendCongrats({ hy: 1448, hm: 8 }, null);
    const reqSend = http.expectOne('/api/admin/rankings/1448/8/send-congrats');
    expect(reqSend.request.method).toBe('POST');
    expect(reqSend.request.body).toEqual({ groupId: null });
    reqSend.flush({ code: 'not_final' }, { status: 409, statusText: 'Conflict' });
    expect(await send).toEqual({ ok: false, error: 'not_final' });

    const offset = api.setHijriOffset(1);
    const reqOff = http.expectOne('/api/admin/settings/hijri-offset');
    expect(reqOff.request.method).toBe('PUT');
    expect(reqOff.request.body).toEqual({ offset: 1 });
    reqOff.flush({ hijriOffset: 1, today: { year: 1448, month: 8, day: 13 } });
    expect((await offset).ok).toBe(true);
  });
});
