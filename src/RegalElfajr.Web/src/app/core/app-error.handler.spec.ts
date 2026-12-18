import { ErrorHandler } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { AppErrorHandler } from './app-error.handler';
import { authErrorText } from './auth-errors';
import { ToastService } from './toast.service';

describe('AppErrorHandler', () => {
  it('logs the error and displays the generic Arabic toast', () => {
    const consoleSpy = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    try {
      TestBed.configureTestingModule({
        providers: [{ provide: ErrorHandler, useClass: AppErrorHandler }],
      });

      const handler = TestBed.inject(ErrorHandler);
      const toast = TestBed.inject(ToastService);
      handler.handleError(new Error('boom'));

      expect(consoleSpy).toHaveBeenCalled();
      expect(toast.message()).toBe(authErrorText('error'));
    } finally {
      consoleSpy.mockRestore();
    }
  });
});
