import { Component, ElementRef, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { validateDisplayName } from '../../core/validators';
import { ArDigitsPipe } from '../../shared/ar-digits.pipe';
import { RosetteComponent } from '../../shared/rosette/rosette.component';
import { ThemeToggleComponent } from '../../shared/theme-toggle/theme-toggle.component';
import { LocalStore } from '../../core/local-store.service';
import { GOVERNORATES, DEFAULT_GOVERNORATE_ID } from '../../core/governorates';
import {
  CHALLENGES,
  ChallengeId,
  DEFAULT_CHALLENGES,
  DEFAULT_QURAN_GOAL,
  habitsForChallenges,
  pagesLabel,
} from '../../core/habits';
import { Settings } from '../../core/models';

interface Coords {
  lat: number;
  lng: number;
}

/** Coordinates are kept to 4 decimals (about 11 m): enough for prayer times, no more precise than needed. */
const round4 = (n: number): number => Math.round(n * 10000) / 10000;

@Component({
  imports: [RouterLink, ArDigitsPipe, RosetteComponent, ThemeToggleComponent],
  selector: 'app-onboarding',
  styleUrl: './onboarding.component.scss',
  templateUrl: './onboarding.component.html',
})
export class OnboardingComponent {
  private readonly store = inject(LocalStore);
  private readonly router = inject(Router);

  protected readonly governorates = GOVERNORATES;
  protected readonly challenges = CHALLENGES;
  protected readonly QURAN_MIN = 1;
  protected readonly QURAN_MAX = 40;

  private readonly nameInput = viewChild<ElementRef<HTMLInputElement>>('nameInput');

  protected readonly name = signal('');
  protected readonly nameTouched = signal(false);
  protected readonly submitted = signal(false);
  protected readonly nameError = computed(() =>
    this.nameTouched() || this.submitted() ? validateDisplayName(this.name()) : null,
  );
  protected readonly governorateId = signal<string>(DEFAULT_GOVERNORATE_ID);
  /** Set only after «استخدم موقعي الحالي» succeeded; cleared when a governorate is picked. */
  protected readonly coords = signal<Coords | null>(null);
  protected readonly locating = signal(false);
  protected readonly locationFailed = signal(false);
  protected readonly chosen = signal<ChallengeId[]>([...DEFAULT_CHALLENGES]);
  protected readonly quranGoal = signal(DEFAULT_QURAN_GOAL);

  protected readonly quranOn = computed(() => this.chosen().includes('quran'));
  protected readonly quranLabel = computed(() => pagesLabel(this.quranGoal()));

  private seeded = false;

  constructor() {
    // Settings are read from IndexedDB asynchronously; fill the form once they are on the device.
    effect(() => {
      if (this.store.ready() && !this.seeded) {
        this.seeded = true;
        untracked(() => this.seed(this.store.settings()));
      }
    });
  }

  protected isOn(id: ChallengeId): boolean {
    return this.chosen().includes(id);
  }

  protected toggle(id: ChallengeId): void {
    this.chosen.update(list => (list.includes(id) ? list.filter(x => x !== id) : [...list, id]));
  }

  protected stepQuran(delta: number): void {
    this.quranGoal.update(n => Math.min(this.QURAN_MAX, Math.max(this.QURAN_MIN, n + delta)));
  }

  protected onName(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
  }

  protected onGovernorate(event: Event): void {
    this.governorateId.set((event.target as HTMLSelectElement).value);
    this.coords.set(null);
    this.locationFailed.set(false);
  }

  /** Coordinates only: nothing else from the device location is read or stored. */
  protected useLocation(): void {
    if (!navigator.geolocation) {
      this.coords.set(null);
      this.locationFailed.set(true);
      return;
    }
    this.locating.set(true);
    navigator.geolocation.getCurrentPosition(
      pos => {
        this.coords.set({ lat: round4(pos.coords.latitude), lng: round4(pos.coords.longitude) });
        this.locationFailed.set(false);
        this.locating.set(false);
      },
      () => {
        this.coords.set(null);
        this.locationFailed.set(true);
        this.locating.set(false);
      },
      { enableHighAccuracy: false, timeout: 10000, maximumAge: 600000 },
    );
  }

  protected async start(event?: Event): Promise<void> {
    event?.preventDefault();
    this.submitted.set(true);
    if (validateDisplayName(this.name()) !== null) {
      this.nameInput()?.nativeElement.focus();
      return;
    }
    const fix = this.coords();
    try {
      await this.store.setSettings({
        name: this.name().trim(),
        governorate: this.governorateId(),
        lat: fix?.lat ?? null,
        lng: fix?.lng ?? null,
        enabledHabits: habitsForChallenges(this.chosen()),
        quranGoal: this.quranGoal(),
        onboardedAt: new Date().toISOString(),
      });
    } catch (err) {
      // Storage blocked: settings are already in memory, so the app still works for this visit.
      console.error('Could not save onboarding settings', err);
    }
    await this.router.navigate(['/today']);
  }

  private seed(s: Settings): void {
    this.name.set(s.name);
    this.governorateId.set(s.governorate ?? DEFAULT_GOVERNORATE_ID);
    this.coords.set(s.lat !== null && s.lng !== null ? { lat: s.lat, lng: s.lng } : null);
    this.quranGoal.set(s.quranGoal);
    if (s.onboardedAt) {
      this.chosen.set(
        CHALLENGES.filter(c => c.habits.every(h => s.enabledHabits.includes(h))).map(c => c.id),
      );
    }
  }
}
