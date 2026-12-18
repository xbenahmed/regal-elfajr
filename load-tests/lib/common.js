import http from 'k6/http';
import { check } from 'k6';

export const BASE_URL = (__ENV.BASE_URL || 'https://localhost:5190').replace(/\/+$/, '');

// Safety guard: refuse to target non-local hosts.
if (!/^https?:\/\/(localhost|127\.0\.0\.1)(:\d+)?$/i.test(BASE_URL)) {
  throw new Error(`Refusing to run load test against non-local host: ${BASE_URL}`);
}

export const API_HEADERS = {
  'Content-Type': 'application/json',
  'X-Requested-With': 'XMLHttpRequest',
};

export function todayCairoKey() {
  const now = new Date(Date.now() + 2 * 3600 * 1000);
  return now.toISOString().slice(0, 10);
}

export function testPassword(seed = '') {
  return __ENV.LOADTEST_PASS || `LoadTest!${seed || 'Pass2026'}`;
}

export function registerAccount(email, password, displayName = 'مستخدم اختبار') {
  const payload = JSON.stringify({
    email,
    password,
    profile: {
      displayName,
      avatarKey: 'av1',
      governorate: 'cairo',
      enabledHabits: ['fajr', 'dhuhr', 'asr', 'maghrib', 'isha', 'quran'],
      quranGoal: 5,
      showOnLeaderboard: true,
      theme: 'light',
    },
  });
  return http.post(`${BASE_URL}/api/auth/register`, payload, { headers: API_HEADERS });
}

export function extractAuthCookie(res) {
  const header = res.headers['Set-Cookie'] || res.headers['set-cookie'];
  const raw = Array.isArray(header) ? header.join('; ') : (header || '');
  const match = raw.match(/__Host-rf_auth=([^;]+)/);
  return match ? `__Host-rf_auth=${match[1]}` : null;
}

export function checkNo5xx(res, label) {
  return check(res, {
    [`${label}: no 5xx`]: r => r.status > 0 && r.status < 500,
  });
}
