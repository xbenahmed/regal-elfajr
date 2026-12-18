import { ErrorHandler, Injectable, inject } from '@angular/core';
import { authErrorText } from './auth-errors';
import { ToastService } from './toast.service';

/** Logs unexpected UI errors and shows a generic Arabic toast so the app never silently breaks. */
@Injectable()
export class AppErrorHandler implements ErrorHandler {
  private readonly toast = inject(ToastService);

  handleError(error: unknown): void {
    console.error(error);
    this.toast.show(authErrorText('error'));
  }
}
