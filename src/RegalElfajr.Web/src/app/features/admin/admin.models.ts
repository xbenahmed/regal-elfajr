import type { DateKey } from '../../core/dates';
import type { GroupKind } from '../../core/models';

/** Mirrors the API's admin DTOs (src/RegalElfajr.Api/Features/Admin/AdminDtos.cs). */
export interface AdminGroupRef { id: string; name: string }
export interface AdminCapabilities {
  broadcast: boolean;
  manageTemplates: boolean;
  manageAllGroups: boolean;
  manageUsers: boolean;
  manageReports: boolean;
  manageSettings: boolean;
}
export interface AdminMe { capabilities: AdminCapabilities; displayName: string; groups: AdminGroupRef[] }

export interface AdminTemplate {
  id: number;
  category: 'encourage' | 'after_prayer' | 'inactive' | 'general';
  text: string;
  isActive: boolean;
  sortOrder: number;
}

export interface UpsertTemplateRequest {
  category: 'encourage' | 'after_prayer' | 'inactive' | 'general';
  text: string;
  isActive: boolean;
  sortOrder: number;
}

export interface AdminGroupReport {
  id: number;
  groupId: string;
  groupName: string;
  groupIsActive: boolean;
  reporterName: string;
  reason: string;
  note: string | null;
  createdAt: string;
  resolvedAt: string | null;
}

export interface SeriesPoint { date: DateKey; fajrMosque: number }
export interface Overview {
  today: DateKey;
  fajrMosqueToday: number;
  fajrHomeToday: number;
  activeUsers7d: number;
  totalUsers: number;
  newInRange: number;
  mosqueRate: number | null;
  inactiveCount: number;
  series: SeriesPoint[];
}

export interface AdminUserRow {
  id: string;
  displayName: string;
  avatarKey: string;
  email: string | null;
  groups: string[];
  governorate: string | null;
  currentStreak: number;
  fajrMosqueDays: number;
  daysInRange: number;
  lastLogDate: DateKey | null;
  status: 'active' | 'stopped';
}
export interface Paged<T> { items: T[]; total: number; page: number; pageSize: number }

export interface ReportLog { date: DateKey; habitKey: string; value: number }
export interface UserReport {
  user: { id: string; displayName: string; avatarKey: string; email: string | null; governorate: string | null; groups: string[]; quranGoal: number; enabledHabits: string[] };
  visibleFrom: DateKey | null;
  logs: ReportLog[];
  currentStreak: number;
  lastLogDate: DateKey | null;
}

export interface InactiveRow { id: string; displayName: string; avatarKey: string; groups: string[]; lastLogDate: DateKey | null; daysSince: number | null }
export interface InactiveResponse { items: InactiveRow[]; total: number }

export type SendTarget = 'users' | 'group' | 'all';
export interface SendMessageRequest {
  target: SendTarget;
  userIds?: string[];
  groupId?: string;
  kind: 'admin' | 'encouragement';
  title: string | null;
  body: string;
}
export interface SentMessage {
  id: number;
  target: 'user' | 'group' | 'all';
  toName: string | null;
  groupName: string | null;
  kind: string;
  title: string | null;
  body: string;
  createdAt: string;
  fromName: string;
  readCount: number;
}

export interface AdminGroup {
  id: string;
  name: string;
  kind: GroupKind;
  place: string | null;
  inviteCode: string;
  isActive: boolean;
  congratsTopN: number;
  memberCount: number;
  admins: { id: string; displayName: string }[];
  mosqueRate: number | null;
  createdByName: string | null;
  createdAt: string;
}
export interface AdminGroupsResponse { items: AdminGroup[]; ungroupedCount: number | null }
export interface AdminAccountRow { id: string; displayName: string; email: string; role: 'SuperAdmin' | 'Admin'; groups: AdminGroupRef[]; lastSeenAt: string | null }

/** `all` = everything in my scope, `none` = users in no group (super admin), else a group id. */
export type AdminScopeValue = 'all' | 'none' | string;

export type ComposeTarget =
  | { kind: 'user'; id: string; name: string }
  | { kind: 'users'; ids: string[]; label: string }
  | { kind: 'group'; id: string; name: string }
  | { kind: 'all' }
  | { kind: 'pick-group'; groups: AdminGroupRef[] };

/** Inclusive date range sent as `from`/`to`. Hijri months come from the device (plan Decision 13). */
export interface DateRange { from: DateKey; to: DateKey }
export type UserStatusFilter = 'all' | 'active' | 'stopped';

export interface SendMessageResponse { messages: number; recipients: number }
export interface TemporaryPasswordResponse { temporaryPassword: string }
export interface InviteCodeResponse { inviteCode: string }
export interface CreateGroupRequest { name: string; kind: GroupKind; place: string | null; codePrefix: string | null; congratsTopN: number }
export interface UpdateGroupRequest { name: string; kind: GroupKind; place: string | null; isActive: boolean; congratsTopN: number }
export interface AdminAccountsResponse { items: AdminAccountRow[] }
export interface AddAdminRequest { email: string; displayName: string | null; groupIds: string[] }
/** 200 = an existing user was promoted; 201 = a new account, with its one-time temporary password. */
export interface AddAdminResponse { admin: AdminAccountRow; temporaryPassword: string | null }

export interface AdminRankingRow {
  rank: number;
  userId: string;
  displayName: string;
  avatarKey: string;
  hidden: boolean;
  fajrMosqueDays: number;
  points: number;
  longestStreak: number;
  congratsSentAt: string | null;
  read: boolean;
}

export interface AdminRanking {
  month: import('../../core/models').RankingMonthInfo;
  scope: 'global' | 'group';
  group: AdminGroupRef | null;
  topN: number;
  rankedCount: number;
  canSend: boolean;
  sentCount: number;
  readCount: number;
  items: AdminRankingRow[];
}

export interface SendCongratsResult {
  sent: number;
  alreadySent: number;
}

export interface HijriOffsetResult {
  hijriOffset: number;
  today: { year: number; month: number; day: number };
}
