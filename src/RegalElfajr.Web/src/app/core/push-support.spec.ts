import { PushEnv, isIos, pushState } from './push-support';

const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 Version/17.4 Mobile/15E148 Safari/604.1';
const MAC = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/17.4 Safari/605.1.15';
const ANDROID = 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/124.0 Mobile Safari/537.36';

function env(over: Partial<PushEnv> = {}): PushEnv {
  return {
    userAgent: ANDROID,
    maxTouchPoints: 5,
    standalone: false,
    hasServiceWorker: true,
    hasPushManager: true,
    hasNotification: true,
    swPushEnabled: true,
    permission: 'default',
    hasSubscription: false,
    pushEnabled: false,
    ...over,
  };
}

describe('isIos', () => {
  it('detects iPhone, iPod and iPad', () => {
    expect(isIos(IPHONE, 5)).toBe(true);
    expect(isIos('Mozilla/5.0 (iPad; CPU OS 17_4 like Mac OS X)', 5)).toBe(true);
    expect(isIos('Mozilla/5.0 (iPod touch; CPU iPhone OS 15_0 like Mac OS X)', 5)).toBe(true);
  });
  it('detects an iPad that reports itself as a Mac, but not a real Mac', () => {
    expect(isIos(MAC, 5)).toBe(true);
    expect(isIos(MAC, 0)).toBe(false);
  });
  it('is false on Android', () => {
    expect(isIos(ANDROID, 5)).toBe(false);
  });
});

describe('pushState', () => {
  it('asks iPhone users in a Safari tab to install first', () => {
    expect(pushState(env({ userAgent: IPHONE, hasPushManager: false }))).toBe('ios-install-first');
  });
  it('treats an iPad that looks like a Mac the same way', () => {
    expect(pushState(env({ userAgent: MAC, maxTouchPoints: 5 }))).toBe('ios-install-first');
  });
  it('is unsupported on an installed iPhone without PushManager (iOS older than 16.4)', () => {
    expect(pushState(env({ userAgent: IPHONE, standalone: true, hasPushManager: false }))).toBe('unsupported');
  });
  it('is off on an installed iPhone with push support', () => {
    expect(pushState(env({ userAgent: IPHONE, standalone: true }))).toBe('off');
  });
  it('is unsupported on a Mac without touch when push is missing, off otherwise', () => {
    expect(pushState(env({ userAgent: MAC, maxTouchPoints: 0, hasNotification: false }))).toBe('unsupported');
    expect(pushState(env({ userAgent: MAC, maxTouchPoints: 0 }))).toBe('off');
  });
  it('is unsupported without a service worker, or when SwPush is disabled (dev mode)', () => {
    expect(pushState(env({ hasServiceWorker: false }))).toBe('unsupported');
    expect(pushState(env({ swPushEnabled: false }))).toBe('unsupported');
  });
  it('is denied when the permission is denied', () => {
    expect(pushState(env({ permission: 'denied' }))).toBe('denied');
  });
  it('is off by default on Android', () => {
    expect(pushState(env())).toBe('off');
  });
  it('is on only with permission, a subscription and the saved choice', () => {
    expect(pushState(env({ permission: 'granted', hasSubscription: true, pushEnabled: true }))).toBe('on');
    expect(pushState(env({ permission: 'granted', hasSubscription: true, pushEnabled: false }))).toBe('off');
    expect(pushState(env({ permission: 'granted', hasSubscription: false, pushEnabled: true }))).toBe('off');
  });
});
