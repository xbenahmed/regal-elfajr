import { Component, inject, input } from '@angular/core';
import { ThemeService } from '../../core/theme.service';

/** Sun/moon button in screen headers; toggles explicitly between dark and light. */
@Component({
  selector: 'app-theme-toggle',
  styleUrl: './theme-toggle.component.scss',
  templateUrl: './theme-toggle.component.html',
})
export class ThemeToggleComponent {
  protected readonly theme = inject(ThemeService);

  /** Use `'glass'` when placed over sky/hero gradients. */
  readonly variant = input<'surface' | 'glass'>('surface');

  protected toggle(): void {
    this.theme.set(this.theme.isLight() ? 'dark' : 'light');
  }
}
