import { Component, computed, input, model, output, signal } from '@angular/core';

let nextId = 0;

@Component({
  selector: 'app-password-field',
  styleUrl: './password-field.component.scss',
  templateUrl: './password-field.component.html',
})
export class PasswordFieldComponent {
  readonly label = input.required<string>();
  readonly autocomplete = input<string>('current-password');
  readonly error = input<string | null>(null);
  readonly value = model<string>('');
  readonly blurred = output<void>();

  readonly inputId = `pw-field-${nextId++}`;
  readonly errorId = `${this.inputId}-error`;
  readonly visible = signal(false);
  readonly inputType = computed(() => (this.visible() ? 'text' : 'password'));

  toggleVisible(): void {
    this.visible.update((v) => !v);
  }

  onInput(event: Event): void {
    this.value.set((event.target as HTMLInputElement).value);
  }
}
