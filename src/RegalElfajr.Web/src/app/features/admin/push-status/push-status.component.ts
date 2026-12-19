import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

interface AdminPushDevice {
  shortId: string;
  createdAt: string;
  updatedAt: string;
  pushHost: string;
  deviceHint: string | null;
  paused: boolean;
  failureCount: number;
  lastSendStatus: string | null;
  lastSendAt: string | null;
  nextReminders: { key: string; label: string; at: string }[];
}

interface AdminPushLogSummary {
  prayerKey: string;
  status: number | null;
  error: string | null;
  count: number;
  latestAt: string;
}

interface AdminPushStatusResponse {
  configured: boolean;
  dispatchKeyConfigured: boolean;
  totalSubscriptions: number;
  activeSubscriptions: number;
  pausedSubscriptions: number;
  failingSubscriptions: number;
  devices: AdminPushDevice[];
  recentLogs: AdminPushLogSummary[];
}

/** SuperAdmin-only diagnostics view for Web Push subscriptions and send logs. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-admin-push-status',
  styleUrl: './push-status.component.scss',
  templateUrl: './push-status.component.html',
})
export class AdminPushStatusComponent implements OnInit {
  private readonly http = inject(HttpClient);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  protected readonly data = signal<AdminPushStatusResponse | null>(null);

  ngOnInit(): void {
    void this.load();
  }

  protected async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const res = await firstValueFrom(this.http.get<AdminPushStatusResponse>('/api/admin/push/status'));
      this.data.set(res);
    } catch {
      this.error.set('تعذّر تحميل حالة الإشعارات.');
    } finally {
      this.loading.set(false);
    }
  }
}
