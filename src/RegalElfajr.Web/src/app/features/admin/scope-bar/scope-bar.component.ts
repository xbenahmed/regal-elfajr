import { Component, DestroyRef, computed, inject, input, output } from '@angular/core';
import { fromDateKey } from '../../../core/dates';
import { HijriService, formatHijri } from '../../../core/hijri.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';
import { AdminScopeStore } from '../admin-scope.store';

const SEARCH_DEBOUNCE_MS = 300;

// Latin digits on purpose: the arDigits pipe decides between ١٢٣ and 123 from the settings.
const GREGORIAN = new Intl.DateTimeFormat('ar-EG', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  numberingSystem: 'latn',
});

interface ScopeOption {
  value: string;
  label: string;
}

/** The admin page header: title, who is signed in, today's dates, the group scope, search and «رسالة للكل». */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-scope-bar',
  styleUrl: './scope-bar.component.scss',
  templateUrl: './scope-bar.component.html',
})
export class ScopeBarComponent {
  readonly title = input('');
  readonly searchable = input(false);
  readonly search = output<string>();
  readonly messageAll = output<void>();

  protected readonly store = inject(AdminScopeStore);
  private readonly hijri = inject(HijriService);
  private searchTimer: ReturnType<typeof setTimeout> | undefined;

  protected readonly roleLabel = computed(() => (this.store.canManageAll() ? 'إدارة' : 'مشرف مجموعة'));
  protected readonly hijriText = computed(() => formatHijri(this.hijri.today()));
  protected readonly gregorianText = computed(() => GREGORIAN.format(fromDateKey(this.store.today())));
  protected readonly searchPlaceholder = computed(() =>
    this.store.canManageAll() ? 'ابحث باسم أو إيميل…' : 'ابحث بالاسم…',
  );

  protected readonly options = computed<ScopeOption[]>(() => {
    const me = this.store.me();
    if (!me) {
      return [];
    }
    const groups = me.groups.map(g => ({ value: g.id, label: g.name }));
    return me.capabilities.manageAllGroups
      ? [{ value: 'all', label: 'كل المجموعات (عام)' }, ...groups, { value: 'none', label: 'بدون مجموعة' }]
      : [{ value: 'all', label: 'كل مجموعاتي' }, ...groups];
  });

  constructor() {
    // A pending search must not fire after the page is gone.
    inject(DestroyRef).onDestroy(() => clearTimeout(this.searchTimer));
  }

  protected onScopeChange(event: Event): void {
    const target = event.target;
    if (target instanceof HTMLSelectElement) {
      void this.store.setScope(target.value);
    }
  }

  protected onSearchInput(event: Event): void {
    const target = event.target;
    if (!(target instanceof HTMLInputElement)) {
      return;
    }
    const value = target.value;
    clearTimeout(this.searchTimer);
    this.searchTimer = setTimeout(() => this.search.emit(value), SEARCH_DEBOUNCE_MS);
  }
}
