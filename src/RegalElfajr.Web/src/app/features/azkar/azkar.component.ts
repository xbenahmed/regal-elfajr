import { Component, OnDestroy, computed, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { ClockService } from '../../core/clock.service';
import { HapticsService } from '../../core/haptics.service';
import { HabitKey } from '../../core/habits';
import { LocalStore } from '../../core/local-store.service';
import { ZikrSizeSetting } from '../../core/models';
import { Zikr, azkar, sacred } from '../../core/sacred-texts';
import { userTimeZone } from '../../core/time-zone';
import { ToastService } from '../../core/toast.service';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { StarIconComponent } from '../../shared/star-icon/star-icon.component';
import { zikrSegments } from './azkar-display';

type AzkarPeriod = 'am' | 'pm';

interface WakeLockSentinelLike {
  release(): Promise<void>;
}

const FONT_CHOICES: readonly { value: ZikrSizeSetting; label: string }[] = [
  { value: 18, label: 'صغير' },
  { value: 21, label: 'عادي' },
  { value: 24, label: 'كبير' },
  { value: 28, label: 'أكبر' },
];

/** Default AM/PM period based on the user's configured time zone hour (never device zone). */
export function defaultAzkarPeriod(now: Date, timeZone = userTimeZone()): AzkarPeriod {
  const hourStr = new Intl.DateTimeFormat('en-US', {
    timeZone,
    hour: 'numeric',
    hourCycle: 'h23',
  }).format(now);
  const hour = Number.parseInt(hourStr, 10);
  return hour >= 3 && hour < 15 ? 'am' : 'pm';
}

/** Unified morning & evening azkar screen with thumb-zone counter, swipe navigation, font sheet, and wake lock. */
@Component({
  imports: [ArDigitsPipe, StarIconComponent],
  selector: 'app-azkar',
  styleUrl: './azkar.component.scss',
  templateUrl: './azkar.component.html',
})
export class AzkarComponent implements OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);
  private readonly toast = inject(ToastService);
  private readonly haptics = inject(HapticsService);

  readonly canCopy = typeof navigator !== 'undefined' && typeof navigator.clipboard?.writeText === 'function';
  readonly fontChoices = FONT_CHOICES;

  readonly period = signal<AzkarPeriod>(this.initialPeriod());
  readonly fontSheetOpen = signal(false);
  readonly bump = signal(false);

  /** Read from docs/content (the accepted-title entry), never typed here. */
  readonly acceptedText = sacred('accepted-title').text;

  readonly habit = computed<HabitKey>(() => (this.period() === 'pm' ? 'azkar_pm' : 'azkar_am'));
  readonly doneLabel = computed(() =>
    this.period() === 'pm' ? 'خلّصت أذكار المساء النهارده' : 'خلّصت أذكار الصباح النهارده',
  );
  readonly items = computed<readonly Zikr[]>(() => azkar(this.period()));
  readonly hasItems = computed(() => this.items().length > 0);
  readonly autoAdvance = computed(() => this.store.settings().azkarAutoAdvance !== false);
  readonly zikrSize = computed(() => this.store.settings().zikrSize ?? 21);

  private readonly logs = this.store.watchLogs(() => ({
    from: this.clock.today(),
    to: this.clock.today(),
  }));
  /** True when today's check for the active period is 1. */
  readonly done = computed(() => (this.logs() ?? []).some(l => l.habitKey === this.habit() && l.value === 1));

  readonly index = signal(0);
  readonly count = signal(0);
  /** True once the last zikr reached 0 during this visit. */
  readonly finished = signal(false);

  readonly position = computed(() => this.index() + 1);
  readonly current = computed<Zikr | undefined>(() => this.items()[this.index()]);
  readonly currentSegments = computed(() => {
    const item = this.current();
    return item ? zikrSegments(item.text) : [];
  });
  readonly remaining = computed(() => Math.max(0, (this.current()?.repeat ?? 0) - this.count()));
  readonly isZikrDone = computed(() => this.remaining() === 0 && (this.current()?.repeat ?? 0) > 0);
  readonly canPrev = computed(() => this.index() > 0 && !this.finished());
  readonly canNext = computed(() => this.index() + 1 < this.items().length && !this.finished());
  readonly progress = computed(() => {
    if (this.finished()) {
      return 100;
    }
    const zikr = this.current();
    const total = this.items().length;
    if (!zikr || total === 0) {
      return 0;
    }
    const inside = zikr.repeat > 0 ? this.count() / zikr.repeat : 0;
    return Math.round(((this.index() + inside) / total) * 100);
  });

  private touchStartX: number | null = null;
  private touchStartY: number | null = null;
  private swiped = false;
  private wakeLock: WakeLockSentinelLike | null = null;
  private bumpTimer: ReturnType<typeof setTimeout> | null = null;

  private readonly onVisibilityChange = (): void => {
    if (typeof document === 'undefined') {
      return;
    }
    if (document.visibilityState === 'visible') {
      void this.acquireWakeLock();
    } else {
      void this.releaseWakeLock();
    }
  };

  constructor() {
    this.route.paramMap.subscribe(params => {
      const p = params.get('period');
      if (p === 'am' || p === 'pm') {
        this.switchPeriod(p);
      }
    });
    if (typeof document !== 'undefined') {
      document.addEventListener('visibilitychange', this.onVisibilityChange);
      void this.acquireWakeLock();
    }
  }

  ngOnDestroy(): void {
    if (this.bumpTimer) {
      clearTimeout(this.bumpTimer);
    }
    if (typeof document !== 'undefined') {
      document.removeEventListener('visibilitychange', this.onVisibilityChange);
    }
    void this.releaseWakeLock();
  }

  switchPeriod(next: AzkarPeriod): void {
    if (this.period() === next) {
      return;
    }
    this.period.set(next);
    this.index.set(0);
    this.count.set(0);
    this.finished.set(false);
  }

  toggleAutoAdvance(): void {
    void this.store.setSetting('azkarAutoAdvance', !this.autoAdvance());
  }

  setZikrSize(size: ZikrSizeSetting): void {
    void this.store.setSetting('zikrSize', size);
    this.fontSheetOpen.set(false);
  }

  /** Counts one tap. Respects auto-advance; finishes on the last tap of the last zikr. */
  tap(): void {
    if (this.swiped) {
      this.swiped = false;
      return;
    }
    const zikr = this.current();
    if (!zikr || this.finished()) {
      return;
    }
    this.triggerBump();
    const next = this.count() + 1;
    if (next < zikr.repeat) {
      this.count.set(next);
      this.haptics.tap();
      return;
    }
    if (this.index() + 1 < this.items().length) {
      if (this.autoAdvance()) {
        this.index.update(i => i + 1);
        this.count.set(0);
        this.haptics.confirm();
      } else {
        this.count.set(zikr.repeat);
        this.haptics.confirm();
      }
    } else {
      this.count.set(zikr.repeat);
      this.finished.set(true);
      this.haptics.complete();
      void this.store.setLog(this.clock.today(), this.habit(), 1);
    }
  }

  prev(): void {
    if (!this.canPrev()) {
      return;
    }
    this.index.update(i => i - 1);
    this.count.set(0);
  }

  next(): void {
    if (!this.canNext()) {
      return;
    }
    this.index.update(i => i + 1);
    this.count.set(0);
  }

  onTouchStart(event: TouchEvent): void {
    const touch = event.changedTouches[0];
    if (!touch) {
      return;
    }
    this.touchStartX = touch.clientX;
    this.touchStartY = touch.clientY;
    this.swiped = false;
  }

  onTouchEnd(event: TouchEvent): void {
    const touch = event.changedTouches[0];
    if (!touch || this.touchStartX === null || this.touchStartY === null) {
      return;
    }
    const dx = touch.clientX - this.touchStartX;
    const dy = touch.clientY - this.touchStartY;
    this.touchStartX = null;
    this.touchStartY = null;
    if (Math.abs(dx) < 48 || Math.abs(dx) < Math.abs(dy)) {
      return;
    }
    this.swiped = true;
    // RTL: swiping right advances to next, swiping left goes back to previous.
    if (dx > 0) {
      this.next();
    } else {
      this.prev();
    }
  }

  restart(): void {
    this.index.set(0);
    this.count.set(0);
    this.finished.set(false);
  }

  /** Copies the current zikr text and reference without advancing the counter. */
  async copy(event: Event): Promise<void> {
    event.stopPropagation();
    const zikr = this.current();
    if (!zikr || !this.canCopy) {
      return;
    }
    const text = zikr.reference ? `${zikr.text}\n— ${zikr.reference}` : zikr.text;
    try {
      await navigator.clipboard.writeText(text);
      this.toast.show('اتنسخ', 2000);
    } catch {
      this.toast.show('تعذّر النسخ', 2000);
    }
  }

  /** Flips today's check for the active period between 1 and 0. */
  toggle(): Promise<void> {
    return this.store.setLog(this.clock.today(), this.habit(), this.done() ? 0 : 1);
  }

  private initialPeriod(): AzkarPeriod {
    const p = this.route.snapshot.paramMap.get('period');
    if (p === 'am' || p === 'pm') {
      return p;
    }
    return defaultAzkarPeriod(this.clock.now());
  }

  private triggerBump(): void {
    this.bump.set(false);
    if (this.bumpTimer) {
      clearTimeout(this.bumpTimer);
    }
    queueMicrotask(() => {
      this.bump.set(true);
      this.bumpTimer = setTimeout(() => this.bump.set(false), 180);
    });
  }

  private async acquireWakeLock(): Promise<void> {
    if (this.wakeLock || typeof navigator === 'undefined') {
      return;
    }
    const nav = navigator as Navigator & {
      wakeLock?: { request(type: 'screen'): Promise<WakeLockSentinelLike> };
    };
    if (!nav.wakeLock?.request) {
      return;
    }
    try {
      this.wakeLock = await nav.wakeLock.request('screen');
    } catch {
      // Ignored when battery saver or permissions deny screen wake lock.
    }
  }

  private async releaseWakeLock(): Promise<void> {
    const lock = this.wakeLock;
    this.wakeLock = null;
    if (!lock) {
      return;
    }
    try {
      await lock.release();
    } catch {
      // Already released.
    }
  }
}
