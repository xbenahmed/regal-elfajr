/** Where the reminders feature stands on this device. Pure, so every branch is unit-tested. */
export type PushState = 'unsupported' | 'ios-install-first' | 'denied' | 'off' | 'on';

export interface PushEnv {
  userAgent: string;
  maxTouchPoints: number;
  /** Running as an installed app (display-mode: standalone or navigator.standalone). */
  standalone: boolean;
  hasServiceWorker: boolean;
  hasPushManager: boolean;
  hasNotification: boolean;
  /** SwPush.isEnabled: false in dev mode, where the service worker is off. */
  swPushEnabled: boolean;
  permission: NotificationPermission | 'unsupported';
  hasSubscription: boolean;
  /** The user's saved choice on this device. */
  pushEnabled: boolean;
}

/** iPhone, iPod, iPad, or an iPad that reports itself as a Mac (a Mac UA with a touch screen). */
export function isIos(userAgent: string, maxTouchPoints: number): boolean {
  if (/iPhone|iPod|iPad/.test(userAgent)) {
    return true;
  }
  return /Macintosh/.test(userAgent) && maxTouchPoints > 1;
}

export function pushState(env: PushEnv): PushState {
  if (isIos(env.userAgent, env.maxTouchPoints) && !env.standalone) {
    return 'ios-install-first';
  }
  if (!env.hasServiceWorker || !env.hasPushManager || !env.hasNotification || !env.swPushEnabled) {
    return 'unsupported';
  }
  if (env.permission === 'denied') {
    return 'denied';
  }
  if (env.permission === 'granted' && env.hasSubscription && env.pushEnabled) {
    return 'on';
  }
  return 'off';
}
