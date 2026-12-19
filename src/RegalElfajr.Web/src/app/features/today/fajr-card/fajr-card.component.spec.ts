import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { HabitKey, PrayerValue } from '../../../core/habits';
import { DEFAULT_SETTINGS } from '../../../core/local-store.service';
import { TodayData } from '../today-data';
import { FajrCardComponent } from './fajr-card.component';

describe('FajrCardComponent collapsible summary (C3)', () => {
  function setup(fajrValue: number | undefined): ComponentFixture<FajrCardComponent> {
    const dataMock = {
      ready: signal(true),
      enabled: signal(new Set<HabitKey>(['fajr'])),
      settings: signal({ ...DEFAULT_SETTINGS, governorate: 'cairo' }),
      today: signal('2026-12-19'),
      yesterday: signal('2026-12-18'),
      value: (k: HabitKey, date?: string) => (k === 'fajr' && (!date || date === '2026-12-19') ? fajrValue : undefined),
      set: async () => undefined,
    };
    TestBed.configureTestingModule({
      imports: [FajrCardComponent],
      providers: [
        provideRouter([]),
        { provide: TodayData, useValue: dataMock },
        { provide: ClockService, useValue: { now: signal(new Date('2026-12-19T10:00:00Z')), today: signal('2026-12-19') } },
      ],
    });
    const fixture = TestBed.createComponent(FajrCardComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('stays expanded when Fajr is not logged yet', () => {
    const fixture = setup(undefined);
    expect(fixture.nativeElement.querySelector('button.summary')).toBeNull();
    expect(fixture.nativeElement.querySelector('.choices')).not.toBeNull();
  });

  it('collapses to a 64px summary row once logged and expands on tap', () => {
    const fixture = setup(PrayerValue.Mosque);
    const summary: HTMLButtonElement | null = fixture.nativeElement.querySelector('button.summary');
    expect(summary).not.toBeNull();
    expect(summary!.textContent).toContain('في المسجد');

    summary!.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.choices')).not.toBeNull();
  });
});
