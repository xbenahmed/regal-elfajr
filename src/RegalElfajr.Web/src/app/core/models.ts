import type { DateKey } from './dates';
import type { HabitKey } from './habits';
import type { AzkarReminders, Reminders } from './reminders';

/** One habit on one day. Mirrors the API's DailyLog (PRD §8). */
export interface DailyLog {
  date: DateKey;
  habitKey: HabitKey;
  /** Prayers: 0 missed · 1 home · 2 mosque. Checkboxes: 0 | 1. Quran: pages. */
  value: number;
  /** ISO time of the last local change; last-write-wins on sync. */
  updatedAt: string;
  /** 0 = waiting to be pushed to the server, 1 = synced. Numbers, because IndexedDB cannot index booleans. */
  synced: 0 | 1;
}

export type DigitsSetting = 'ar' | 'latn';
export type ThemeSetting = 'system' | 'dark' | 'light';
export type ZikrSizeSetting = 18 | 21 | 24 | 28;
export type FontScaleSetting = 0.9 | 1 | 1.15;

/** Everything the device remembers about the user, stored in the `settings` table one row per key. */
export interface Settings {
  name: string;
  /** Governorate id from governorates.ts, or null when the user picked "my location". */
  governorate: string | null;
  lat: number | null;
  lng: number | null;
  enabledHabits: HabitKey[];
  quranGoal: number;
  hijriOffset: number;
  digits: DigitsSetting;
  theme: ThemeSetting;
  /** Zikr reading font size in px (18/34, 21/40, 24/46, 28/52). */
  zikrSize: ZikrSizeSetting;
  /** Optional global root font scale (0.9 / 1 / 1.15, device-local). */
  fontScale?: FontScaleSetting;
  /** Automatically advance to the next zikr when count reaches 0 (device-local). */
  azkarAutoAdvance?: boolean;
  /** Android vibration feedback on key taps when supported (device-local). */
  hapticsEnabled?: boolean;
  /** ISO time the app was first opened on this device. */
  firstOpenedAt: string | null;
  /** ISO time onboarding was finished; null until then. */
  onboardedAt: string | null;
  /** ISO time the «احفظ تقدّمي» banner was last dismissed. */
  saveBannerDismissedAt: string | null;
  /** Prayer reminders (Web Push) are on for this device. */
  pushEnabled: boolean;
  /** Paused in-app without deleting the browser subscription or server row. */
  pushPaused: boolean;
  /** Minutes before each prayer (0 = at the adhan), null = off. */
  pushReminders: Reminders;
  /** Morning/evening azkar reminders (minutes after Fajr/Asr), null = off. */
  pushAzkarReminders: AzkarReminders;
  /** Opt-in «سجّل فجرك» reminder, 20 minutes after Fajr, only if Fajr is not logged. */
  pushFajrLogReminder: boolean;
  /** The browser subscription's endpoint the server knows about. */
  pushEndpoint: string | null;
  /** The VAPID public key the subscription was made with (detects key rotation). */
  pushServerKey: string | null;
  /** JSON of the last registration request the server accepted; null = nothing synced yet. */
  pushSynced: string | null;
  /** The last "Fajr logged" ping the server accepted, as "yyyy-MM-dd:true|false". */
  pushFajrLoggedSynced: string | null;
  pushAzkarAmLoggedSynced: string | null;
  pushAzkarPmLoggedSynced: string | null;
  /** ISO time the Today reminder card was dismissed (hidden for 7 days). */
  pushCardDismissedAt: string | null;
  /** ISO time the Today PWA install card was dismissed on this device. */
  installCardDismissedAt: string | null;
  /** ISO time the iOS install instructions card was dismissed (14-day cooldown). */
  iosInstallDismissedAt: string | null;
  /** ISO time the server said reminders are unavailable (no keys configured). */
  pushUnavailableAt: string | null;
  /** The signed-in account on this device; null for a guest. */
  account: AccountInfo | null;
  /** Preset avatar id (av1…av5) the user picked; null until they pick one. */
  avatarKey: string | null;
  /** Leaderboard opt-in. Never on by default; the register checkbox decides. */
  showOnLeaderboard: boolean;
  /** Opt-in to receive anonymous encouragement phrases from group members and admins. */
  allowEncouragement?: boolean;
  /** Server cursor of the last completed sync; null = pull everything. */
  syncCursor: string | null;
  /** ISO time of the last completed sync. */
  lastSyncAt: string | null;
  /** ISO time the profile (name, avatar, governorate, habits, goal, leaderboard) last changed on this device or on the server. */
  profileUpdatedAt: string | null;
  /** The profile changed on this device and is waiting to be pushed. */
  profileDirty: boolean;
  /** Last «مجموعتي» answer, shown offline. */
  groupsCache: MyGroup[] | null;
  /** Last inbox answer, shown offline. */
  inboxCache: InboxResponse | null;
  /** Message ids read offline, waiting to be sent. */
  pendingReads: number[];
  /** Pending invite code from a /join link, kept until the visitor has an account. */
  pendingJoinCode: string | null;
  /** Cached leaderboards by `global:hy-hm` or `group:id:hy-hm`, at most 6 entries. */
  leaderboardCache: Record<string, CachedBoard> | null;
  /** Cached `/api/leaderboard/me` response, shown offline. */
  myRanksCache: CachedMyRanks | null;
}

export type MonthStatus = 'live' | 'closing' | 'final';

export interface RankingMonthInfo {
  hy: number;
  hm: number;
  from: DateKey;
  to: DateKey;
  status: MonthStatus;
  finalizesAt: string;
  finalizedAt: string | null;
}

export interface LeaderboardItem {
  rank: number;
  displayName: string | null;
  avatarKey: string | null;
  fajrMosqueDays: number;
  isMe: boolean;
  recipientToken?: string | null;
}

export interface MyStanding {
  rank: number;
  fajrMosqueDays: number;
  points: number;
  longestStreak: number;
  hidden: boolean;
}

export interface Leaderboard {
  month: RankingMonthInfo;
  scope: 'global' | 'group';
  group: { id: string; name: string } | null;
  topN: number;
  rankedCount: number;
  memberCount: number | null;
  items: LeaderboardItem[];
  me: MyStanding | null;
}

export interface MyGroupRank {
  groupId: string;
  rank: number | null;
  memberCount: number;
  fajrMosqueDays: number;
}

export interface Honor {
  hy: number;
  hm: number;
  kind: 'global' | 'group';
  groupName: string | null;
  rank: number;
  fajrMosqueDays: number;
  sentAt: string;
}

export interface MyRanks {
  month: RankingMonthInfo;
  hidden: boolean;
  global: { rank: number; fajrMosqueDays: number } | null;
  groups: MyGroupRank[];
  honor: Honor | null;
}

export interface MonthRef {
  hy: number;
  hm: number;
}

export type BoardRef = { kind: 'global' } | { kind: 'group'; id: string };

export interface CachedBoard {
  data: Leaderboard;
  fetchedAt: string;
}

export interface CachedMyRanks {
  data: MyRanks;
  fetchedAt: string;
}

/** Profile keys: changing one marks the profile dirty so it syncs (last write wins). */
export const PROFILE_KEYS = [
  'name',
  'avatarKey',
  'governorate',
  'enabledHabits',
  'quranGoal',
  'showOnLeaderboard',
  'allowEncouragement',
  'theme',
  'zikrSize',
] as const;

/** Who owns the data on this device. */
export interface AccountInfo {
  userId: string;
  email: string;
  roles: string[];
  mustChangePassword: boolean;
  /** The server answered 401: keep working locally and ask the user to sign in again. */
  sessionExpired: boolean;
}

/** Server profile (mirrors the API's ProfileDto). */
export interface ProfileDto {
  displayName: string;
  avatarKey: string;
  governorate: string | null;
  enabledHabits: HabitKey[];
  quranGoal: number;
  showOnLeaderboard: boolean;
  allowEncouragement?: boolean;
  theme: ThemeSetting;
  zikrSize?: ZikrSizeSetting;
  onboardedAt?: string | null;
  updatedAt: string;
}

/** The signed-in user as the API returns it. */
export interface AccountDto {
  id: string;
  email: string;
  roles: string[];
  mustChangePassword: boolean;
  profile: ProfileDto;
}

/** One log row on the wire. */
export interface SyncLogDto {
  date: DateKey;
  habitKey: HabitKey;
  value: number;
  updatedAt: string;
}

export interface SyncProfileUpdate extends Omit<ProfileDto, 'updatedAt'> {
  updatedAt: string;
}

export interface SyncRequest {
  cursor: string | null;
  timeZone: string;
  profile: SyncProfileUpdate | null;
  logs: SyncLogDto[];
}

export interface SyncResponse {
  cursor: string;
  hasMore: boolean;
  profileRejected: boolean;
  profile: ProfileDto | null;
  hijriOffset?: number;
  logs: SyncLogDto[];
  rejected: { date: DateKey; habitKey: string; reason: 'window' | 'habit' | 'value' }[];
}

export type SettingKey = keyof Settings;

/** The anonymous registration sent to PUT /api/push/subscription. No name, no coordinates, no logs. */
export interface PushSubscriptionRequest {
  endpoint: string;
  keys: { p256dh: string; auth: string };
  /** Governorate id (never lat/lng). */
  governorate: string;
  timeZone: string;
  digits: DigitsSetting;
  reminders: Reminders;
  fajrLogReminder: boolean;
  azkar?: AzkarReminders;
  replacesEndpoint?: string;
  replacesAuth?: string;
}

export interface PushDiagnosticResponse {
  path: string;
  status: number;
  subscriptionId: string;
  paused?: boolean;
  scheduledFor?: string | null;
  nextReminderAt?: string | null;
  nextReminderLabel?: string | null;
  lastSendStatus?: string | null;
  lastSendAt?: string | null;
}

export type GroupKind = 'mosque' | 'friends' | 'area' | 'other';
export type SelfGroupKind = 'friends' | 'mosque' | 'area';

export interface CreateSelfGroupRequest {
  name: string;
  kind: SelfGroupKind;
  place: string | null;
}

/** A group I belong to. Aggregates only: the API never sends a member list (PRD §12.4). */
export interface MyGroup {
  id: string;
  name: string;
  kind: GroupKind;
  place: string | null;
  inviteCode: string;
  memberCount: number;
  admins: string[];
  fajrMosqueToday: number;
  joinedAt: string;
  isAdmin: boolean;
}

export interface GroupPreview {
  name: string;
  kind: GroupKind;
  place: string | null;
  memberCount: number;
  admins: string[];
  alreadyMember: boolean;
}

export interface InboxMessage {
  id: number;
  kind: 'admin' | 'encouragement' | 'congrats';
  title: string | null;
  body: string;
  createdAt: string;
  fromName: string | null;
  group: { id: string; name: string } | null;
  read: boolean;
}

export interface InboxResponse {
  unread: number;
  items: InboxMessage[];
}
