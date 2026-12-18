import { Component, inject } from '@angular/core';
import { ToastService } from '../../core/toast.service';

/** Floating toast banner for global unexpected/network errors. */
@Component({
  selector: 'app-toast',
  styleUrl: './toast.component.scss',
  templateUrl: './toast.component.html',
})
export class ToastComponent {
  protected readonly toast = inject(ToastService);
}
