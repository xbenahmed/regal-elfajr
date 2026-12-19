import { Component, effect, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { LocalStore } from './core/local-store.service';
import { ToastComponent } from './shared/toast/toast.component';

@Component({
  imports: [RouterOutlet, ToastComponent],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  private readonly store = inject(LocalStore);

  constructor() {
    effect(() => {
      document.documentElement.dataset['zikrSize'] = String(this.store.settings().zikrSize ?? 21);
    });
  }
}
