import { ApplicationConfig, ErrorHandler, provideBrowserGlobalErrorListeners, isDevMode, provideAppInitializer, inject } from '@angular/core';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideRouter, withInMemoryScrolling } from '@angular/router';
import { routes } from './app.routes';
import { provideServiceWorker } from '@angular/service-worker';
import { AppErrorHandler } from './core/app-error.handler';
import { csrfHeaderInterceptor } from './core/csrf.interceptor';
import { httpErrorInterceptor } from './core/http-error.interceptor';
import { AuthService } from './core/auth.service';
import { InstallPromptService } from './core/install-prompt.service';
import { SwLifecycleService } from './core/sw-lifecycle.service';
import { SyncService } from './core/sync.service';
import { ThemeService } from './core/theme.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    { provide: ErrorHandler, useClass: AppErrorHandler },
    provideRouter(routes, withInMemoryScrolling({ anchorScrolling: 'enabled' })),
    provideHttpClient(withFetch(), withInterceptors([csrfHeaderInterceptor, httpErrorInterceptor])),
    provideServiceWorker('ngsw-worker.js', {
      enabled: !isDevMode(),
      registrationStrategy: 'registerWhenStable:30000',
    }),
    provideAppInitializer(() => {
      inject(ThemeService);
      inject(SwLifecycleService);
      inject(InstallPromptService);
      inject(AuthService);
      inject(SyncService);
    }),
  ],
};
