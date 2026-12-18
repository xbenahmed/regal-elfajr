import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { firstValueFrom } from 'rxjs';

export interface EncouragementTemplate {
  id: number;
  category: string;
  text: string;
  isActive: boolean;
  sortOrder: number;
}

export type GroupReportReason = 'inappropriate_name' | 'spam' | 'other';

@Injectable({ providedIn: 'root' })
export class EncouragementService {
  private readonly http = inject(HttpClient);
  private cached: EncouragementTemplate[] | null = null;

  async templates(force = false): Promise<EncouragementTemplate[]> {
    if (this.cached && !force) return this.cached;
    const list = await firstValueFrom(this.http.get<EncouragementTemplate[]>('/api/encouragement/templates'));
    this.cached = list;
    return list;
  }

  async send(groupId: string, recipientToken: string, templateId: number): Promise<void> {
    await firstValueFrom(this.http.post(`/api/groups/${groupId}/encourage`, { recipientToken, templateId }));
  }

  async reportGroup(groupId: string, reason: GroupReportReason, note?: string): Promise<{ reported: boolean; duplicate: boolean }> {
    return firstValueFrom(this.http.post<{ reported: boolean; duplicate: boolean }>(`/api/groups/${groupId}/report`, { reason, note: note?.trim() || null }));
  }

  async reportByCode(code: string, reason: GroupReportReason, note?: string): Promise<{ reported: boolean; duplicate: boolean }> {
    return firstValueFrom(this.http.post<{ reported: boolean; duplicate: boolean }>('/api/groups/report', { code, reason, note: note?.trim() || null }));
  }
}
