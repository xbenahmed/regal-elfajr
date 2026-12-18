import { DailyLog, SyncResponse } from './models';

export interface SyncPlan {
  /** Server rows to write (synced = 1): new rows, and rows that won last-write-wins. */
  puts: DailyLog[];
  /** Pushed local rows that did not change since the request: flip them to synced = 1. */
  markSynced: DailyLog[];
}

const key = (r: { date: string; habitKey: string }) => `${r.date}|${r.habitKey}`;
const instant = (iso: string) => Date.parse(iso);

/** The next rows to push: oldest edit first, at most `size`. */
export function pickBatch(unsynced: readonly DailyLog[], size: number): DailyLog[] {
  return [...unsynced].sort((a, b) => instant(a.updatedAt) - instant(b.updatedAt)).slice(0, size);
}

/**
 * Decides what to write after one sync call. Last write wins per (date, habit) on the edit time.
 * Instants are compared with Date.parse, never as strings: the server writes `+00:00`, the device writes `Z`.
 *
 * @param current the local rows now (read inside the same transaction that applies the plan)
 * @param pushed  the rows exactly as they were sent
 */
export function planApply(current: readonly DailyLog[], pushed: readonly DailyLog[], response: SyncResponse): SyncPlan {
  const local = new Map(current.map(r => [key(r), r]));
  const puts = new Map<string, DailyLog>();

  for (const server of response.logs) {
    const mine = local.get(key(server));
    if (!mine || instant(server.updatedAt) > instant(mine.updatedAt)) {
      puts.set(key(server), { date: server.date, habitKey: server.habitKey, value: server.value, updatedAt: server.updatedAt, synced: 1 });
    }
  }

  const markSynced: DailyLog[] = [];
  for (const sent of pushed) {
    const now = local.get(key(sent));
    const unchanged = now && now.synced === 0 && instant(now.updatedAt) === instant(sent.updatedAt) && now.value === sent.value;
    if (unchanged && !puts.has(key(sent))) {
      markSynced.push({ ...now, synced: 1 });
    }
  }
  return { puts: [...puts.values()], markSynced };
}
