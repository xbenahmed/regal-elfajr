import { Component, computed, input, output } from '@angular/core';
import { DateKey, dayOfWeek } from '../../../core/dates';
import { DayStat, FajrState, MonthStats } from '../../../core/stats.service';
import { ArDigitsPipe } from '../../../shared/ar-digits.pipe';

type StatePainted = Exclude<FajrState, 'future'>;

const STATE_LABELS: Record<StatePainted, string> = {
  mosque: 'في المسجد',
  home: 'في البيت',
  missed: 'فاتتني',
  none: 'مش متسجّل',
};

/** Week starts on Saturday, as in the design. */
const WEEKDAYS = ['سبت', 'أحد', 'اثنين', 'ثلاثاء', 'أربعاء', 'خميس', 'جمعة'] as const;

const LEGEND: readonly { state: StatePainted; label: string }[] = [
  { state: 'mosque', label: 'في المسجد' },
  { state: 'home', label: 'في البيت' },
  { state: 'missed', label: 'فاتتني' },
  { state: 'none', label: 'مش متسجّل' },
];

interface Cell {
  key: string;
  /** 'blank' = leading empty cell before the 1st of the month. */
  state: FajrState | 'blank';
  /** Hijri day number with Latin digits (the template localizes them). */
  text: string;
  /** «٥ جمادى الآخرة — في المسجد», used as title and aria-label. */
  label: string;
  today: boolean;
  day?: DayStat;
}

/** «صلاة الفجر — يوم بيوم»: one Hijri month as a calendar, plus the legend. */
@Component({
  imports: [ArDigitsPipe],
  selector: 'app-month-calendar',
  styleUrl: './month-calendar.component.scss',
  templateUrl: './month-calendar.component.html',
})
export class MonthCalendarComponent {
  readonly stats = input.required<MonthStats>();
  readonly monthName = input.required<string>();
  readonly today = input.required<DateKey>();
  readonly daySelected = output<DayStat>();

  protected readonly weekdays = WEEKDAYS;
  protected readonly legend = LEGEND;

  protected readonly cells = computed<Cell[]>(() => {
    const { days } = this.stats();
    if (days.length === 0) {
      return [];
    }
    const name = this.monthName();
    const today = this.today();
    const leading = (dayOfWeek(days[0].date) + 1) % 7;

    const cells: Cell[] = [];
    for (let i = 0; i < leading; i++) {
      cells.push({ key: `blank-${i}`, state: 'blank', text: '', label: '', today: false });
    }
    for (const day of days) {
      const label =
        day.fajr === 'future'
          ? `${day.hijriDay} ${name}`
          : `${day.hijriDay} ${name} — ${STATE_LABELS[day.fajr]}`;
      cells.push({
        key: day.date,
        state: day.fajr,
        text: String(day.hijriDay),
        label,
        today: day.date === today,
        day,
      });
    }
  return cells;
  });

  protected select(cell: Cell): void {
    if (cell.day) {
      this.daySelected.emit(cell.day);
    }
  }
}
