import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, firstValueFrom } from 'rxjs';
import type { AuthResult } from '../../core/auth.service';
import { AUTH_ERRORS, AuthError } from '../../core/auth-errors';
import type { MonthRef } from '../../core/models';
import type {
  AddAdminRequest,
  AddAdminResponse,
  AdminAccountRow,
  AdminAccountsResponse,
  AdminGroup,
  AdminGroupsResponse,
  AdminMe,
  AdminRanking,
  AdminScopeValue,
  AdminUserRow,
  CreateGroupRequest,
  DateRange,
  HijriOffsetResult,
  InactiveResponse,
  InviteCodeResponse,
  Overview,
  Paged,
  SendCongratsResult,
  SendMessageRequest,
  SendMessageResponse,
  SentMessage,
  TemporaryPasswordResponse,
  UpdateGroupRequest,
  UserReport,
  UserStatusFilter,
} from './admin.models';

/** Builds the query string, leaving out every key whose value is undefined. */
function query(values: Record<string, string | number | undefined>): HttpParams {
  let params = new HttpParams();
  for (const [key, value] of Object.entries(values)) {
    if (value !== undefined) {
      params = params.set(key, String(value));
    }
  }
  return params;
}

/** `all` sends no groupId; `none` and a group id are sent as they are. */
function groupFilter(scope: AdminScopeValue): string | undefined {
  return scope === 'all' ? undefined : scope;
}

function rangeParts(range?: DateRange): { from?: string; to?: string } {
  return range ? { from: range.from, to: range.to } : {};
}

/** Page 1 is the server's default, so it is not sent. */
function pageParam(page?: number): number | undefined {
  return page === undefined || page === 1 ? undefined : page;
}

/** Admin API. Every call resolves to an AuthResult, never throws. */
@Injectable({ providedIn: 'root' })
export class AdminApiService {
  private readonly http = inject(HttpClient);

  me(): Promise<AuthResult<AdminMe>> {
    return this.call(() => this.http.get<AdminMe>('/api/admin/me'));
  }

  overview(scope: AdminScopeValue, range: DateRange): Promise<AuthResult<Overview>> {
    return this.call(() =>
      this.http.get<Overview>('/api/admin/overview', {
        params: query({ groupId: groupFilter(scope), ...rangeParts(range) }),
      }),
    );
  }

  users(
    scope: AdminScopeValue,
    opts: { q?: string; status?: UserStatusFilter; range: DateRange; page?: number },
  ): Promise<AuthResult<Paged<AdminUserRow>>> {
    const q = opts.q?.trim();
    const status = opts.status === undefined || opts.status === 'all' ? undefined : opts.status;
    return this.call(() =>
      this.http.get<Paged<AdminUserRow>>('/api/admin/users', {
        params: query({
          groupId: groupFilter(scope),
          q: q || undefined,
          status,
          ...rangeParts(opts.range),
          page: pageParam(opts.page),
        }),
      }),
    );
  }

  report(userId: string, range: DateRange): Promise<AuthResult<UserReport>> {
    return this.call(() =>
      this.http.get<UserReport>(`/api/admin/users/${encodeURIComponent(userId)}/report`, {
        params: query(rangeParts(range)),
      }),
    );
  }

  inactive(scope: AdminScopeValue, days = 3): Promise<AuthResult<InactiveResponse>> {
    return this.call(() =>
      this.http.get<InactiveResponse>('/api/admin/inactive', {
        params: query({ groupId: groupFilter(scope), days }),
      }),
    );
  }

  sendMessage(request: SendMessageRequest): Promise<AuthResult<SendMessageResponse>> {
    return this.call(() => this.http.post<SendMessageResponse>('/api/admin/messages', request));
  }

  sentMessages(scope: AdminScopeValue, page = 1): Promise<AuthResult<Paged<SentMessage>>> {
    return this.call(() =>
      this.http.get<Paged<SentMessage>>('/api/admin/messages', {
        params: query({ groupId: groupFilter(scope), page: pageParam(page) }),
      }),
    );
  }

  resetPassword(userId: string): Promise<AuthResult<TemporaryPasswordResponse>> {
    return this.call(() =>
      this.http.post<TemporaryPasswordResponse>(`/api/admin/users/${encodeURIComponent(userId)}/reset-password`, {}),
    );
  }

  groups(range?: DateRange): Promise<AuthResult<AdminGroupsResponse>> {
    return this.call(() =>
      this.http.get<AdminGroupsResponse>('/api/admin/groups', { params: query(rangeParts(range)) }),
    );
  }

  regenerateCode(groupId: string): Promise<AuthResult<InviteCodeResponse>> {
    return this.call(() =>
      this.http.post<InviteCodeResponse>(`/api/admin/groups/${encodeURIComponent(groupId)}/regenerate-code`, {}),
    );
  }

  createGroup(request: CreateGroupRequest): Promise<AuthResult<AdminGroup>> {
    return this.call(() => this.http.post<AdminGroup>('/api/admin/groups', request));
  }

  updateGroup(groupId: string, request: UpdateGroupRequest): Promise<AuthResult<AdminGroup>> {
    return this.call(() => this.http.put<AdminGroup>(`/api/admin/groups/${encodeURIComponent(groupId)}`, request));
  }

  deleteGroup(groupId: string): Promise<AuthResult<void>> {
    return this.call(() => this.http.delete<void>(`/api/admin/groups/${encodeURIComponent(groupId)}`));
  }

  removeGroupAdmin(groupId: string, userId: string): Promise<AuthResult<void>> {
    return this.call(() =>
      this.http.delete<void>(`/api/admin/groups/${encodeURIComponent(groupId)}/admins/${encodeURIComponent(userId)}`),
    );
  }

  admins(): Promise<AuthResult<AdminAccountsResponse>> {
    return this.call(() => this.http.get<AdminAccountsResponse>('/api/admin/admins'));
  }

  addAdmin(request: AddAdminRequest): Promise<AuthResult<AddAdminResponse>> {
    return this.call(() => this.http.post<AddAdminResponse>('/api/admin/admins', request));
  }

  setAdminGroups(adminId: string, groupIds: string[]): Promise<AuthResult<{ admin: AdminAccountRow }>> {
    return this.call(() =>
      this.http.put<{ admin: AdminAccountRow }>(`/api/admin/admins/${encodeURIComponent(adminId)}/groups`, { groupIds }),
    );
  }

  demoteAdmin(adminId: string): Promise<AuthResult<void>> {
    return this.call(() => this.http.delete<void>(`/api/admin/admins/${encodeURIComponent(adminId)}`));
  }

  rankings(month: MonthRef, scope: AdminScopeValue): Promise<AuthResult<AdminRanking>> {
    return this.call(() =>
      this.http.get<AdminRanking>(`/api/admin/rankings/${month.hy}/${month.hm}`, {
        params: query({ groupId: groupFilter(scope) }),
      }),
    );
  }

  sendCongrats(month: MonthRef, groupId: string | null): Promise<AuthResult<SendCongratsResult>> {
    return this.call(() =>
      this.http.post<SendCongratsResult>(`/api/admin/rankings/${month.hy}/${month.hm}/send-congrats`, { groupId }),
    );
  }

  setHijriOffset(offset: -1 | 0 | 1): Promise<AuthResult<HijriOffsetResult>> {
    return this.call(() =>
      this.http.put<HijriOffsetResult>('/api/admin/settings/hijri-offset', { offset }),
    );
  }

  encourageInactive(groupId: string, templateId: number, days = 3): Promise<AuthResult<{ sent: number }>> {
    return this.call(() =>
      this.http.post<{ sent: number }>(`/api/admin/groups/${encodeURIComponent(groupId)}/encourage-inactive`, { templateId, days }),
    );
  }

  templates(): Promise<AuthResult<import('./admin.models').AdminTemplate[]>> {
    return this.call(() => this.http.get<import('./admin.models').AdminTemplate[]>('/api/admin/templates'));
  }

  createTemplate(req: import('./admin.models').UpsertTemplateRequest): Promise<AuthResult<import('./admin.models').AdminTemplate>> {
    return this.call(() => this.http.post<import('./admin.models').AdminTemplate>('/api/admin/templates', req));
  }

  updateTemplate(id: number, req: import('./admin.models').UpsertTemplateRequest): Promise<AuthResult<import('./admin.models').AdminTemplate>> {
    return this.call(() => this.http.put<import('./admin.models').AdminTemplate>(`/api/admin/templates/${id}`, req));
  }

  disableTemplate(id: number): Promise<AuthResult<void>> {
    return this.call(() => this.http.delete<void>(`/api/admin/templates/${id}`));
  }

  groupReports(includeResolved = false): Promise<AuthResult<import('./admin.models').AdminGroupReport[]>> {
    return this.call(() =>
      this.http.get<import('./admin.models').AdminGroupReport[]>('/api/admin/group-reports', {
        params: query({ includeResolved: includeResolved ? 'true' : undefined }),
      }),
    );
  }

  disableReportedGroup(reportId: number): Promise<AuthResult<{ disabled: boolean; resolved: number }>> {
    return this.call(() =>
      this.http.post<{ disabled: boolean; resolved: number }>(`/api/admin/group-reports/${reportId}/disable-group`, {}),
    );
  }

  dismissGroupReport(reportId: number): Promise<AuthResult<void>> {
    return this.call(() =>
      this.http.post<void>(`/api/admin/group-reports/${reportId}/dismiss`, {}),
    );
  }

  dbSize(): Promise<AuthResult<{ usedMb: number; quotaMb: number; percent: number; level: 'ok' | 'warning' | 'critical' }>> {
    return this.call(() =>
      this.http.get<{ usedMb: number; quotaMb: number; percent: number; level: 'ok' | 'warning' | 'critical' }>('/api/admin/system/db-size'),
    );
  }

  /**
   * Same mapping as AuthService, plus: a 401/403 without a known code is `out_of_scope`
   * (the admin shell shows the forbidden copy).
   */
  private async call<T>(request: () => Observable<T>): Promise<AuthResult<T>> {
    try {
      return { ok: true, value: await firstValueFrom(request()) };
    } catch (err) {
      if (err instanceof HttpErrorResponse) {
        if (err.status === 0) {
          return { ok: false, error: 'offline' };
        }
        const code = (err.error as { code?: string } | null)?.code;
        if (code && AUTH_ERRORS.includes(code as AuthError)) {
          return { ok: false, error: code as AuthError };
        }
        if (err.status === 401 || err.status === 403) {
          return { ok: false, error: 'out_of_scope' };
        }
      }
      return { ok: false, error: 'error' };
    }
  }
}
