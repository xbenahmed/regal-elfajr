import { Injectable, Signal, effect, signal } from '@angular/core';
import Dexie, { type Table } from 'dexie';
import { DateKey, canLogDate, todayKey } from './dates';
import { DEFAULT_CHALLENGES, DEFAULT_QURAN_GOAL, HabitKey, habitsForChallenges } from './habits';
import { DailyLog, PROFILE_KEYS, SettingKey, Settings, SyncResponse } from './models';
import { pickBatch, planApply } from './sync-merge';
import { DEFAULT_AZKAR_REMINDERS, DEFAULT_FAJR_LOG_REMINDER, DEFAULT_REMINDERS } from './reminders';

interface SettingRow<K extends SettingKey = SettingKey> {
  key: K;
  value: Settings[K];
}

class RegalDb extends Dexie {
  logs!: Table<DailyLog, [DateKey, HabitKey]>;
  settings!: Table<SettingRow, SettingKey>;

  constructor() {
    super('regal-elfajr');
    this.version(1).stores({
      logs: '[date+habitKey], date, synced',
      settings: 'key',
    });
  }
}

export const DEFAULT_SETTINGS: Settings = {
  name: '',
  governorate: null,
  lat: null,
  lng: null,
  enabledHabits: habitsForChallenges(DEFAULT_CHALLENGES),
  quranGoal: DEFAULT_QURAN_GOAL,
  hijriOffset: 0,
  digits: 'ar',
  theme: 'light',
  zikrSize: 21,
  fontScale: 1,
  azkarAutoAdvance: true,
  hapticsEnabled: true,
  firstOpenedAt: null,
  onboardedAt: null,
  saveBannerDismissedAt: null,
  pushEnabled: false,
  pushPaused: false,
  pushReminders: DEFAULT_REMINDERS,
  pushAzkarReminders: DEFAULT_AZKAR_REMINDERS,
  pushFajrLogReminder: DEFAULT_FAJR_LOG_REMINDER,
  pushEndpoint: null,
  pushServerKey: null,
  pushSynced: null,
  pushFajrLoggedSynced: null,
  pushAzkarAmLoggedSynced: null,
  pushAzkarPmLoggedSynced: null,
  pushCardDismissedAt: null,
  installCardDismissedAt: null,
  iosInstallDismissedAt: null,
  pushUnavailableAt: null,
  account: null,
  avatarKey: null,
  showOnLeaderboard: false,
  allowEncouragement: true,
  syncCursor: null,
  lastSyncAt: null,
  profileUpdatedAt: null,
  profileDirty: false,
  groupsCache: null,
  inboxCache: null,
  pendingReads: [],
  pendingJoinCode: null,
  leaderboardCache: null,
  myRanksCache: null,
};

/**
 * What `clearAccountData()` resets (logout, delete, another user on a shared phone): the account, the sync state, the
 * profile, and the group/inbox/ranking caches with their pending work. Device preferences (incl. hijriOffset) stay.
 */
export const ACCOUNT_DATA_RESET: Readonly<Partial<Settings>> = {
  account: null,
  syncCursor: null,
  lastSyncAt: null,
  profileUpdatedAt: null,
  profileDirty: false,
  name: '',
  avatarKey: null,
  showOnLeaderboard: false,
  allowEncouragement: true,
  theme: 'light',
  zikrSize: 21,
  pushSynced: null,
  groupsCache: null,
  inboxCache: null,
  pendingReads: [],
  pendingJoinCode: null,
  leaderboardCache: null,
  myRanksCache: null,
};

export class LogWindowError extends Error {
  constructor(date: DateKey) {
    super(`Logging is allowed for today and yesterday only (got ${date}).`);
  }
}

/**
 * The only place that touches IndexedDB. Every user action writes here first; the UI reads back
 * through `watchLogs`/`settings`, and SyncService (M2) pushes rows with `synced = 0`.
 */
@Injectable({ providedIn: 'root' })
export class LocalStore {
  private readonly db = new RegalDb();

  private readonly version = signal(0);
  /** Bumped after every log write so screens recompute. */
  readonly logsVersion = this.version.asReadonly();

  private readonly settingsState = signal<Settings>(DEFAULT_SETTINGS);
  private readonly settingsLoaded = signal(false);
  /** All settings, defaults until `ready()` is true. */
  readonly settings = this.settingsState.asReadonly();
  readonly ready = this.settingsLoaded.asReadonly();
  /** Resolves once settings are read from the device. */
  readonly loaded: Promise<void> = this.loadSettings();

  /** Writes one log for today or yesterday. Throws LogWindowError for any other day. */
  async setLog(date: DateKey, habitKey: HabitKey, value: number, now: Date = new Date()): Promise<void> {
    if (!canLogDate(date, todayKey(now))) {
      throw new LogWindowError(date);
    }
    await this.db.logs.put({ date, habitKey, value, updatedAt: now.toISOString(), synced: 0 });
    this.version.update(v => v + 1);
  }

  /** Logs with `from <= date <= to`. */
  logsBetween(from: DateKey, to: DateKey): Promise<DailyLog[]> {
    return this.db.logs.where('date').between(from, to, true, true).toArray();
  }

  /** Every log on the device (stats such as the longest streak need the whole history). */
  allLogs(): Promise<DailyLog[]> {
    return this.db.logs.toArray();
  }

  /**
   * A signal with the logs in a range, refreshed when the range changes or any log is written.
   * Keeps the previous value while reloading, so the screen never flickers. Call in an injection context.
   */
  watchLogs(range: () => { from: DateKey; to: DateKey } | null): Signal<DailyLog[] | undefined> {
    const out = signal<DailyLog[] | undefined>(undefined);
    effect(onCleanup => {
      const r = range();
      this.version();
      if (!r) {
        return;
      }
      let stale = false;
      onCleanup(() => (stale = true));
      this.logsBetween(r.from, r.to).then(rows => {
        if (!stale) {
          out.set(rows);
        }
      });
    });
    return out.asReadonly();
  }

  getSetting<K extends SettingKey>(key: K): Settings[K] {
    return this.settingsState()[key];
  }

  async setSetting<K extends SettingKey>(key: K, value: Settings[K]): Promise<void> {
    await this.setSettings({ [key]: value } as Pick<Settings, K>);
  }

  /**
   * Saves several settings in one transaction. A change to a profile key (name, avatar, governorate, habits, goal,
   * leaderboard choice) stamps `profileUpdatedAt` and marks the profile dirty so it syncs, unless it comes from the server.
   */
  async setSettings(patch: Partial<Settings>, opts: { fromServer?: boolean } = {}): Promise<void> {
    if (!opts.fromServer) {
      const current = this.settingsState();
      const changed = PROFILE_KEYS.some(k => k in patch && JSON.stringify(patch[k]) !== JSON.stringify(current[k]));
      if (changed) {
        patch = { ...patch, profileUpdatedAt: new Date().toISOString(), profileDirty: true };
      }
    }
    const rows = (Object.keys(patch) as SettingKey[]).map(key => ({ key, value: patch[key] }) as SettingRow);
    this.settingsState.update(s => ({ ...s, ...patch }));
    await this.db.settings.bulkPut(rows);
  }

  /** Rows waiting to be pushed, oldest edit first, at most `limit`. */
  async unsyncedLogs(limit: number): Promise<DailyLog[]> {
    return pickBatch(await this.db.logs.where('synced').equals(0).toArray(), limit);
  }

  countUnsynced(): Promise<number> {
    return this.db.logs.where('synced').equals(0).count();
  }

  /**
   * Writes the result of one sync call in a single transaction (rows, then the cursor), so a crash never moves the
   * cursor past rows that were not stored.
   */
  async applySync(pushed: readonly DailyLog[], response: SyncResponse, syncedAt: string): Promise<void> {
    await this.db.transaction('rw', this.db.logs, this.db.settings, async () => {
      const keys = new Map<string, [DateKey, HabitKey]>();
      for (const r of [...pushed, ...response.logs]) {
        keys.set(r.date + '|' + r.habitKey, [r.date, r.habitKey as HabitKey]);
      }
      const current = (await this.db.logs.bulkGet([...keys.values()])).filter((r): r is DailyLog => !!r);
      const plan = planApply(current, pushed, response);
      await this.db.logs.bulkPut([...plan.markSynced, ...plan.puts]);
      await this.db.settings.bulkPut([
        { key: 'syncCursor', value: response.cursor },
        { key: 'lastSyncAt', value: syncedAt },
      ]);
    });
    this.settingsState.update(s => ({ ...s, syncCursor: response.cursor, lastSyncAt: syncedAt }));
    this.version.update(v => v + 1);
  }

  /** Marks every log as waiting again (used when a sign-in starts a merge, so nothing is assumed synced). */
  async markAllUnsynced(): Promise<void> {
    await this.db.logs.toCollection().modify({ synced: 0 });
    this.version.update(v => v + 1);
  }

  /** Logout / delete / another user: removes the logs and everything account related. Device preferences stay. */
  async clearAccountData(): Promise<void> {
    const reset = ACCOUNT_DATA_RESET;
    await this.db.transaction('rw', this.db.logs, this.db.settings, async () => {
      await this.db.logs.clear();
      await this.db.settings.bulkPut((Object.keys(reset) as SettingKey[]).map(key => ({ key, value: reset[key] }) as SettingRow));
    });
    this.settingsState.update(s => ({ ...s, ...reset }));
    this.version.update(v => v + 1);
  }

  private async loadSettings(): Promise<void> {
    try {
      const rows = await this.db.settings.toArray();
      const stored = Object.fromEntries(rows.map(r => [r.key, r.value])) as Partial<Settings>;
      this.settingsState.set({ ...DEFAULT_SETTINGS, ...stored });
      if (!stored.firstOpenedAt) {
        await this.setSetting('firstOpenedAt', new Date().toISOString());
      }
    } catch (err) {
      // Storage blocked (e.g. some private modes): the app still runs on defaults for this visit.
      console.error('Could not read settings from IndexedDB', err);
    } finally {
      this.settingsLoaded.set(true);
    }
  }
}
