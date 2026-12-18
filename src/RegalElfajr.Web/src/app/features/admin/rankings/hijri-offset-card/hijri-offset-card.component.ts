import { Component, computed, effect, inject, output, signal } from '@angular/core';
import { authErrorText } from '../../../../core/auth-errors';
import { ClockService } from '../../../../core/clock.service';
import { formatHijri, hijriOfKey } from '../../../../core/hijri.service';
import { LocalStore } from '../../../../core/local-store.service';
import { ArDigitsPipe } from '../../../../shared/ar-digits.pipe';
import { AdminApiService } from '../../admin-api.service';

@Component({
  selector: 'app-hijri-offset-card',
  imports: [ArDigitsPipe],
  templateUrl: './hijri-offset-card.component.html',
  styleUrl: './hijri-offset-card.component.scss',
})
export class HijriOffsetCardComponent {
  private readonly api = inject(AdminApiService);
  private readonly store = inject(LocalStore);
  private readonly clock = inject(ClockService);

  readonly saved = output<void>();

  protected readonly options: readonly { value: -1 | 0 | 1; label: string }[] = [
    { value: -1, label: 'أخّر يوم' },
    { value: 0, label: 'من غير تعديل' },
    { value: 1, label: 'قدّم يوم' },
  ];

  protected readonly choice = signal<-1 | 0 | 1>(0);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly savedMsg = signal(false);

  protected readonly preview = computed(() => {
    const todayHijri = hijriOfKey(this.clock.today(), this.choice());
    return `النهارده: ${formatHijri(todayHijri)}`;
  });

  constructor() {
    effect(() => {
      const o = this.store.settings().hijriOffset;
      if (o === -1 || o === 0 || o === 1) {
        this.choice.set(o);
      }
    });
  }

  protected pick(v: -1 | 0 | 1): void {
    this.choice.set(v);
    this.error.set(null);
    this.savedMsg.set(false);
  }

  protected async save(): Promise<void> {
    if (this.busy()) {
      return;
    }
    this.busy.set(true);
    this.error.set(null);
    this.savedMsg.set(false);
    const val = this.choice();
    const res = await this.api.setHijriOffset(val);
    this.busy.set(false);
    if (!res.ok) {
      this.error.set(authErrorText(res.error));
      return;
    }
    await this.store.setSettings({ hijriOffset: res.value.hijriOffset }, { fromServer: true });
    this.savedMsg.set(true);
    this.saved.emit();
  }
}
