import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ClockService } from '../../../core/clock.service';
import { DEFAULT_SETTINGS, LocalStore } from '../../../core/local-store.service';
import { ThemeService } from '../../../core/theme.service';
import { TodayHeaderComponent } from './today-header.component';

describe('TodayHeaderComponent greeting (A3)', () => {
  function setup(name: string, isoNow: string): ComponentFixture<TodayHeaderComponent> {
    const settings = signal({ ...DEFAULT_SETTINGS, name, governorate: 'cairo', digits: 'latn' as const });
    const now = signal(new Date(isoNow));
    TestBed.configureTestingModule({
      imports: [TodayHeaderComponent],
      providers: [
        provideRouter([]),
        { provide: LocalStore, useValue: { settings, ready: signal(true) } },
        { provide: ClockService, useValue: { now, today: signal('2026-12-19') } },
        { provide: ThemeService, useValue: { isLight: signal(true), toggle: () => undefined } },
      ],
    });
    const fixture = TestBed.createComponent(TodayHeaderComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('shows «السلام عليكم، <name>» regardless of morning or evening hour', () => {
    const morning = setup('أحمد', '2026-12-19T04:00:00Z');
    expect(morning.nativeElement.querySelector('.greet').textContent.trim()).toBe('السلام عليكم، أحمد');

    TestBed.resetTestingModule();
    const evening = setup('أحمد', '2026-12-19T18:00:00Z');
    expect(evening.nativeElement.querySelector('.greet').textContent.trim()).toBe('السلام عليكم، أحمد');
  });

  it('shows «السلام عليكم» without a name when empty', () => {
    const fixture = setup('   ', '2026-12-19T10:00:00Z');
    expect(fixture.nativeElement.querySelector('.greet').textContent.trim()).toBe('السلام عليكم');
  });
});
