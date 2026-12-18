import { DailyLog, SyncResponse } from './models';
import { pickBatch, planApply } from './sync-merge';

const T = (m: number) => new Date(Date.UTC(2026, 11, 16, 10, m, 0)).toISOString();
const Tz = (m: number) => T(m).replace('Z', '+00:00'); // the server writes +00:00, the device writes Z

function row(habitKey: DailyLog['habitKey'], value: number, m: number, synced: 0 | 1 = 0, date = '2026-12-16'): DailyLog {
  return { date, habitKey, value, updatedAt: T(m), synced };
}

function response(logs: SyncResponse['logs'] = [], rejected: SyncResponse['rejected'] = []): SyncResponse {
  return { cursor: '5', hasMore: false, profileRejected: false, profile: null, logs, rejected };
}

describe('pickBatch', () => {
  it('takes the oldest edits first and respects the size', () => {
    const rows = [row('asr', 1, 30), row('fajr', 2, 10), row('dhuhr', 1, 20)];
    expect(pickBatch(rows, 2).map(r => r.habitKey)).toEqual(['fajr', 'dhuhr']);
  });

  it('does not change the input', () => {
    const rows = [row('asr', 1, 30), row('fajr', 2, 10)];
    pickBatch(rows, 5);
    expect(rows.map(r => r.habitKey)).toEqual(['asr', 'fajr']);
  });
});

describe('planApply', () => {
  it('stores a new server row as synced', () => {
    const plan = planApply([], [], response([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(5) }]));
    expect(plan.puts).toEqual([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(5), synced: 1 }]);
    expect(plan.markSynced).toEqual([]);
  });

  it('overwrites a synced local row with a newer server row, comparing instants not strings', () => {
    const local = row('fajr', 1, 5, 1);
    const plan = planApply([local], [], response([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(9) }]));
    expect(plan.puts.map(r => r.value)).toEqual([2]);
  });

  it('ignores a server row that is the same instant written with +00:00', () => {
    const local = row('fajr', 1, 5, 1);
    const plan = planApply([local], [], response([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(5) }]));
    expect(plan.puts).toEqual([]);
  });

  it('keeps an unsynced local row that is newer than the server row', () => {
    const local = row('fajr', 2, 9, 0);
    const plan = planApply([local], [], response([{ date: '2026-12-16', habitKey: 'fajr', value: 0, updatedAt: Tz(5) }]));
    expect(plan.puts).toEqual([]);
    expect(plan.markSynced).toEqual([]);
  });

  it('marks a pushed row synced when it did not change during the request', () => {
    const pushed = row('fajr', 2, 5);
    const plan = planApply([{ ...pushed }], [pushed], response([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(5) }]));
    expect(plan.markSynced).toEqual([{ ...pushed, synced: 1 }]);
    expect(plan.puts).toEqual([]);
  });

  it('leaves a pushed row unsynced when it was edited during the request', () => {
    const pushed = row('fajr', 2, 5);
    const edited = row('fajr', 1, 8);
    const plan = planApply([edited], [pushed], response());
    expect(plan.markSynced).toEqual([]);
    expect(plan.puts).toEqual([]);
  });

  it('marks a rejected row synced and keeps its value', () => {
    const pushed = row('fajr', 2, 5, 0, '2026-12-01');
    const plan = planApply([{ ...pushed }], [pushed], response([], [{ date: '2026-12-01', habitKey: 'fajr', reason: 'window' }]));
    expect(plan.markSynced).toEqual([{ ...pushed, synced: 1 }]);
    expect(plan.puts).toEqual([]);
  });

  it('overwrites a pushed row that lost last-write-wins with the server row', () => {
    const pushed = row('fajr', 0, 5);
    const plan = planApply([{ ...pushed }], [pushed], response([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(9) }]));
    expect(plan.puts).toEqual([{ date: '2026-12-16', habitKey: 'fajr', value: 2, updatedAt: Tz(9), synced: 1 }]);
    expect(plan.markSynced).toEqual([]); // the put already carries synced: 1
  });
});
