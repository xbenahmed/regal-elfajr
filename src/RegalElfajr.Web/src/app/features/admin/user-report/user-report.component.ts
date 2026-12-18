import { Component, ElementRef, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map } from 'rxjs';
import { AVATAR_KEYS, AvatarKey, avatarBackground } from '../../../core/avatars';
import { AuthError, authErrorText } from '../../../core/auth-errors';
import { DateKey, formatGregorianShort, fromDateKey } from '../../../core/dates';
import { HABIT_KEYS, HabitKey } from '../../../core/habits';
import { HIJRI_MONTHS, HijriService, hijriMonthRange, shiftHijriMonth } from '../../../core/hijri.service';
import { DailyLog } from '../../../core/models';
import { relativeDay } from '../../../core/relative-day';
import { HijriMonthSpan, MonthStats, indexLogs, monthStats } from '../../../core/stats.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { MonthCalendarComponent } from '../../progress/month-calendar/month-calendar.component';
import { AdminApiService } from '../admin-api.service';
import { AdminScopeStore } from '../admin-scope.store';
import type { ComposeTarget, DateRange, ReportLog, UserReport } from '../admin.models';
import { ComposeMessageComponent } from '../compose-message/compose-message.component';
import { TempPasswordComponent } from '../temp-password/temp-password.component';

const HABIT_NAMES: readonly string[] = HABIT_KEYS;

function isHabitKey(key: string): key is HabitKey {
  return HABIT_NAMES.includes(key);
}

function toAvatarKey(value: string): AvatarKey {
  return (AVATAR_KEYS as readonly string[]).includes(value) ? (value as AvatarKey) : 'av1';
}

/** Latin digits here; the arDigits pipe localizes them with the rest of the screen. */
const VISIBLE_FROM_FORMAT = new Intl.DateTimeFormat('ar-EG-u-nu-latn', { day: 'numeric', month: 'long', year: 'numeric' });

/** The report-API logs as the calendar's DailyLog rows (the report is read-only, so they are already synced). */
function toDailyLogs(logs: readonly ReportLog[]): DailyLog[] {
  const out: DailyLog[] = [];
  for (const log of logs) {
    if (isHabitKey(log.habitKey)) {
      out.push({ date: log.date, habitKey: log.habitKey, value: log.value, updatedAt: '', synced: 1 });
    }
  }
  return out;
}

/** A report as loaded, with the Hijri month it covers. */
interface LoadedReport {
  report: UserReport;
  span: HijriMonthSpan;
}

interface ReportSummary {
  mosque: number;
  home: number;
  missed: number;
  pages: number;
  azkarDays: number;
}

interface ReportRequest {
  id: string;
  span: HijriMonthSpan;
  range: DateRange;
}

/** «تقرير مستخدم»: one user's Fajr calendar and totals for a Hijri month, with «رسالة» and «كلمة سر مؤقتة». */
@Component({
  imports: [ArDigitsPipe, RouterLink, MonthCalendarComponent, ComposeMessageComponent, TempPasswordComponent],
  selector: 'app-admin-user-report',
  styleUrl: './user-report.component.scss',
  templateUrl: './user-report.component.html',
})
export class UserReportComponent {
  private readonly api = inject(AdminApiService);
  private readonly hijri = inject(HijriService);
  private readonly route = inject(ActivatedRoute);
  private readonly scope = inject(AdminScopeStore);

  protected readonly today = this.scope.today;

  private readonly resetDialog = viewChild.required<ElementRef<HTMLDialogElement>>('resetDialog');

  protected readonly userId = toSignal(
    this.route.paramMap.pipe(map(params => params.get('id') ?? '')),
    { initialValue: this.route.snapshot.paramMap.get('id') ?? '' },
  );

  /** The Hijri month on screen; starts at the admin's current month. */
  protected readonly month = signal<{ year: number; month: number }>({
    year: this.scope.month().year,
    month: this.scope.month().month,
  });

  /** Full Hijri month (the calendar shows its future days faded, as on the Progress screen). */
  protected readonly span = computed<HijriMonthSpan>(() => {
    const m = this.month();
    const r = hijriMonthRange(m.year, m.month, this.hijri.offset());
    return { year: m.year, month: m.month, from: r.from, to: r.to };
  });

  protected readonly monthName = computed(() => HIJRI_MONTHS[this.month().month - 1]);
  protected readonly title = computed(() => `${this.monthName()} ${this.month().year}`);
  protected readonly rangeLabel = computed(() => {
    const s = this.span();
    return `${formatGregorianShort(s.from)} – ${formatGregorianShort(s.to)}`;
  });

  /** True on the current Hijri month (or later): the «next» button is disabled. */
  protected readonly atLatestMonth = computed(() => {
    const t = this.hijri.today();
    const m = this.month();
    return m.year * 12 + m.month >= t.year * 12 + t.month;
  });

  /** The request covers the month, clamped to today: the server rejects `to` past today + 1. */
  private readonly request = computed<ReportRequest>(() => {
    const span = this.span();
    const today = this.today();
    return {
      id: this.userId(),
      span,
      range: { from: span.from, to: span.to < today ? span.to : today },
    };
  });

  /** The last loaded report. It stays on screen while the next month loads. */
  private readonly loaded = signal<LoadedReport | null>(null);
  protected readonly loadError = signal<AuthError | null>(null);
  protected readonly loadErrorText = computed(() => {
    const error = this.loadError();
    return error === null ? null : authErrorText(error);
  });

  /** The loaded report, when it is this user's (a different id clears the header). */
  private readonly current = computed<LoadedReport | null>(() => {
    const l = this.loaded();
    return l !== null && l.report.user.id === this.userId() ? l : null;
  });

  protected readonly header = computed<UserReport | null>(() => this.current()?.report ?? null);

  /** The report for the month on screen; null while that month loads (the calendar and chips wait for it). */
  private readonly shown = computed<LoadedReport | null>(() => {
    const c = this.current();
    const span = this.span();
    return c !== null && c.span.year === span.year && c.span.month === span.month ? c : null;
  });

  protected readonly stats = computed<MonthStats | null>(() => {
    const s = this.shown();
    if (s === null) {
      return null;
    }
    return monthStats(
      indexLogs(toDailyLogs(s.report.logs)),
      s.span,
      this.today(),
      s.report.user.quranGoal,
      this.hijri.offset(),
    );
  });

  protected readonly summary = computed<ReportSummary | null>(() => {
    const s = this.shown();
    const stats = this.stats();
    if (s === null || stats === null) {
      return null;
    }
    let pages = 0;
    const azkarDays = new Set<DateKey>();
    for (const log of s.report.logs) {
      if (log.habitKey === 'quran') {
        pages += log.value;
      } else if ((log.habitKey === 'azkar_am' || log.habitKey === 'azkar_pm') && log.value > 0) {
        azkarDays.add(log.date);
      }
    }
    return {
      mosque: stats.fajr.mosque,
      home: stats.fajr.home,
      missed: stats.fajr.missed,
      pages,
      azkarDays: azkarDays.size,
    };
  });

  protected readonly displayName = computed(() => this.header()?.user.displayName ?? '');
  protected readonly avatarBg = computed(() => avatarBackground(toAvatarKey(this.header()?.user.avatarKey ?? '')));
  protected readonly groupsLabel = computed(() => {
    const groups = this.header()?.user.groups ?? [];
    return groups.length > 0 ? groups.join('، ') : 'بدون مجموعة';
  });
  protected readonly lastLabel = computed(() => {
    const last = this.header()?.lastLogDate;
    return last ? relativeDay(last, this.today()) : '—';
  });
  protected readonly visibleFromLabel = computed(() => {
    const from = this.header()?.visibleFrom;
    return from ? VISIBLE_FROM_FORMAT.format(fromDateKey(from)) : null;
  });

  protected readonly composeOpen = signal(false);
  protected readonly composeTarget = computed<ComposeTarget | null>(() => {
    const user = this.header()?.user;
    return user ? { kind: 'user', id: this.userId(), name: user.displayName } : null;
  });

  protected readonly resetBusy = signal(false);
  protected readonly resetError = signal<AuthError | null>(null);
  protected readonly resetErrorText = computed(() => {
    const error = this.resetError();
    return error === null ? null : authErrorText(error);
  });
  /** Shown once in the dialog; closing the dialog forgets it. */
  protected readonly tempPassword = signal<string | null>(null);

  private loadSeq = 0;

  constructor() {
    effect(() => {
      const req = this.request();
      untracked(() => {
        void this.load(req);
      });
    });
  }

  protected shift(by: number): void {
    if (by > 0 && this.atLatestMonth()) {
      return;
    }
    const m = this.month();
    this.month.set(shiftHijriMonth(m.year, m.month, by));
  }

  /** Only the latest request may write: a fast month change must not show an older month. */
  private async load(req: ReportRequest): Promise<void> {
    const seq = ++this.loadSeq;
    this.loadError.set(null);
    const result = await this.api.report(req.id, req.range);
    if (seq !== this.loadSeq) {
      return;
    }
    if (result.ok) {
      this.loaded.set({ report: result.value, span: req.span });
    } else {
      this.loaded.set(null);
      this.loadError.set(result.error);
    }
  }

  protected openReset(): void {
    this.resetError.set(null);
    this.tempPassword.set(null);
    this.resetDialog().nativeElement.showModal();
  }

  protected closeReset(): void {
    this.resetDialog().nativeElement.close();
  }

  protected onResetClosed(): void {
    this.tempPassword.set(null);
    this.resetError.set(null);
  }

  /** Esc must not close the dialog while the reset is on its way: the new password would be lost. */
  protected onResetCancel(event: Event): void {
    if (this.resetBusy()) {
      event.preventDefault();
    }
  }

  protected async confirmReset(): Promise<void> {
    this.resetBusy.set(true);
    this.resetError.set(null);
    const result = await this.api.resetPassword(this.userId());
    this.resetBusy.set(false);
    if (result.ok) {
      this.tempPassword.set(result.value.temporaryPassword);
    } else {
      this.resetError.set(result.error);
    }
  }
}
