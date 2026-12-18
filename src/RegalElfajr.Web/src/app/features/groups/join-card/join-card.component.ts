import { Component, computed, input, output, signal } from '@angular/core';
import { validateInviteCode } from '../../../core/validators';

/** «انضم لمجموعة بالكود». Emits the trimmed raw code; the parent normalizes and previews. */
@Component({
  selector: 'app-join-card',
  styleUrl: './join-card.component.scss',
  templateUrl: './join-card.component.html',
})
export class JoinCardComponent {
  readonly busy = input(false);
  /** Arabic error line to show under the field, or null. */
  readonly error = input<string | null>(null);
  readonly submitted = output<string>();

  protected readonly code = signal('');
  protected readonly touched = signal(false);
  protected readonly submitAttempted = signal(false);
  protected readonly clientError = computed(() =>
    this.touched() || this.submitAttempted() ? validateInviteCode(this.code()) : null,
  );
  protected readonly shownError = computed(() => this.error() ?? this.clientError());

  protected submit(event: Event): void {
    event.preventDefault();
    this.submitAttempted.set(true);
    const value = this.code().trim();
    if (this.busy() || validateInviteCode(value) !== null) {
      return;
    }
    this.submitted.emit(value);
  }
}
