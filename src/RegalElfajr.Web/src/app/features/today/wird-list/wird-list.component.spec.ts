import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ClockService } from '../../../core/clock.service';
import { HabitKey, PrayerValue } from '../../../core/habits';
import { DEFAULT_SETTINGS } from '../../../core/local-store.service';
import { ToastService } from '../../../core/toast.service';
import { TodayData } from '../today-data';
import { WirdListComponent } from './wird-list.component';

describe('WirdListComponent (C1, C4, C5)', () => {
  let values: Record<string, number | undefined>;
  let toastSpy: { show: ReturnType<typeof vi.fn> };
  let setCalls: { key: HabitKey; value: number }[];

  function setup(isoNow: string, initialValues: Record<string, number | undefined> = {}): ComponentFixture<WirdListComponent> {
    values = { ...initialValues };
    setCalls = [];
    toastSpy = { show: vi.fn() };
    const enabled = new Set<HabitKey>(['fajr', 'dhuhr', 'asr', 'maghrib', 'isha', 'azkar_am', 'azkar_pm', 'quran']);
    const dataMock = {
      ready: signal(true),
      enabled: signal(enabled),
      settings: signal({ ...DEFAULT_SETTINGS, governorate: 'cairo', quranGoal: 4 }),
      today: signal('2026-12-19'),
      value: (k: HabitKey) => values[k],
      set: async (k: HabitKey, v: number) => {
        setCalls.push({ key: k, value: v });
        values[k] = v;
      },
    };
    TestBed.configureTestingModule({
      imports: [WirdListComponent],
      providers: [
        { provide: TodayData, useValue: dataMock },
        { provide: ClockService, useValue: { now: signal(new Date(isoNow)), today: signal('2026-12-19') } },
        { provide: ToastService, useValue: toastSpy },
      ],
    });
    const fixture = TestBed.createComponent(WirdListComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('C1: renders whole-row checkbox button for azkar_am without nested link', () => {
    const fixture = setup('2026-12-19T12:00:00Z');
    const cb: HTMLButtonElement | null = fixture.nativeElement.querySelector('button[role="checkbox"]');
    expect(cb).not.toBeNull();
    expect(cb!.textContent).toContain('أذكار الصباح');
    expect(cb!.querySelector('a')).toBeNull();
    cb!.click();
    expect(setCalls).toEqual([{ key: 'azkar_am', value: 1 }]);
  });

  it('C4: opens bottom sheet for reached prayer and shows time toast for future prayer', () => {
    // 10:00 UTC == 12:00 Cairo (after Dhuhr, before Isha)
    const fixture = setup('2026-12-19T10:00:00Z');
    const chips: NodeListOf<HTMLButtonElement> = fixture.nativeElement.querySelectorAll('button.chip');
    const dhuhr = Array.from(chips).find(b => b.textContent?.trim() === 'الظهر')!;
    const isha = Array.from(chips).find(b => b.textContent?.trim() === 'العشاء')!;

    isha.click();
    expect(toastSpy.show).toHaveBeenCalledTimes(1);
    expect(toastSpy.show.mock.calls[0][0]).toContain('العشاء');

    dhuhr.click();
    fixture.detectChanges();
    const sheet: HTMLElement | null = fixture.nativeElement.querySelector('.rf-sheet');
    expect(sheet).not.toBeNull();
    const mosqueBtn = Array.from(sheet!.querySelectorAll('button')).find(b => b.textContent?.trim() === 'في المسجد')!;
    mosqueBtn.click();
    expect(setCalls).toEqual([{ key: 'dhuhr', value: PrayerValue.Mosque }]);
  });

  it('C5: always renders minus button (disabled at 0) and opens quick-pick sheet', () => {
    const fixture = setup('2026-12-19T12:00:00Z', { quran: 0 });
    const minus: HTMLButtonElement = fixture.nativeElement.querySelector('button[aria-label="قلّل صفحة"]');
    const plus: HTMLButtonElement = fixture.nativeElement.querySelector('button[aria-label="زوّد صفحة"]');
    expect(minus).not.toBeNull();
    expect(plus).not.toBeNull();
    expect(minus.disabled).toBe(true);

    const pickBtn: HTMLButtonElement = fixture.nativeElement.querySelector('button.quran-pick');
    pickBtn.click();
    fixture.detectChanges();
    const sheet = fixture.nativeElement.querySelector('.rf-sheet');
    expect(sheet).not.toBeNull();
    expect(sheet.textContent).toContain('قرأت كام صفحة');
  });
});
