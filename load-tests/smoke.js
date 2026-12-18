import http from 'k6/http';
import { check, sleep } from 'k6';
import { API_HEADERS, BASE_URL, extractAuthCookie, registerAccount, testPassword, todayCairoKey } from './lib/common.js';

export const options = {
  insecureSkipTLSVerify: true,
  vus: 1,
  duration: '1m',
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<1000'],
  },
};

const RUN_ID = Date.now().toString(36);
// Valid synthetic base64url keys matching PushEndpointValidator lengths (65B starting with 0x04 -> 87 chars; 16B auth -> 22 chars).
const SYNTHETIC_P256DH = 'B' + 'A'.repeat(86);
const SYNTHETIC_AUTH = 'A'.repeat(22);

export function setup() {
  const password = testPassword(RUN_ID);
  const email = `smoke-${RUN_ID}@load.test`;
  const reg = registerAccount(email, password, 'كريم');
  check(reg, { 'setup register 201': r => r.status === 201 });

  const cookie = extractAuthCookie(reg);
  const grp = http.post(
    `${BASE_URL}/api/groups`,
    JSON.stringify({ name: `شلة ${RUN_ID}`, kind: 'friends', place: 'القاهرة' }),
    { headers: cookie ? { ...API_HEADERS, Cookie: cookie } : API_HEADERS },
  );
  check(grp, { 'setup create group 201': r => r.status === 201 });
  const groupId = grp.json('id');

  return { email, password, groupId };
}

let sessionCookie = null;

export default function (data) {
  const today = todayCairoKey();

  // 1. Public SPA & anonymous endpoints
  check(http.get(`${BASE_URL}/`), { 'GET / 200': r => r.status === 200 });
  check(http.get(`${BASE_URL}/start`), { 'GET /start 200': r => r.status === 200 });
  check(http.get(`${BASE_URL}/api/health`), { 'GET /api/health 200': r => r.status === 200 });
  check(http.get(`${BASE_URL}/api/push/public-key`), { 'GET /api/push/public-key 200': r => r.status === 200 });

  const subEndpoint = `https://fcm.googleapis.com/fcm/send/smoke-${RUN_ID}-${__ITER}`;
  const putPush = http.put(
    `${BASE_URL}/api/push/subscription`,
    JSON.stringify({
      endpoint: subEndpoint,
      keys: { p256dh: SYNTHETIC_P256DH, auth: SYNTHETIC_AUTH },
      governorate: 'cairo',
      timeZone: 'Africa/Cairo',
      digits: 'ar',
      reminders: { fajr: 15, dhuhr: null, asr: null, maghrib: null, isha: null },
      fajrLogReminder: false,
    }),
    { headers: API_HEADERS },
  );
  check(putPush, { 'PUT /api/push/subscription 204': r => r.status === 204 });

  const unsub = http.post(
    `${BASE_URL}/api/push/unsubscribe`,
    JSON.stringify({ endpoint: subEndpoint, auth: SYNTHETIC_AUTH }),
    { headers: API_HEADERS },
  );
  check(unsub, { 'POST /api/push/unsubscribe 204': r => r.status === 204 });

  // 2. Signed-in flow (login once per VU; k6 clears cookieJar between iterations so carry sessionCookie manually)
  if (!sessionCookie) {
    const loginRes = http.post(
      `${BASE_URL}/api/auth/login`,
      JSON.stringify({ email: data.email, password: data.password }),
      { headers: API_HEADERS },
    );
    check(loginRes, { 'POST /api/auth/login 200': r => r.status === 200 });
    sessionCookie = extractAuthCookie(loginRes);
  }

  const authHeaders = sessionCookie ? { ...API_HEADERS, Cookie: sessionCookie } : API_HEADERS;

  check(http.get(`${BASE_URL}/api/auth/me`, { headers: authHeaders }), { 'GET /api/auth/me 200': r => r.status === 200 });

  const syncRes = http.post(
    `${BASE_URL}/api/sync`,
    JSON.stringify({
      cursor: null,
      timeZone: 'Africa/Cairo',
      profile: null,
      logs: [{ date: today, habitKey: 'fajr', value: 2, updatedAt: new Date().toISOString() }],
    }),
    { headers: authHeaders },
  );
  check(syncRes, { 'POST /api/sync 200': r => r.status === 200 });

  check(http.get(`${BASE_URL}/api/leaderboard`, { headers: authHeaders }), { 'GET /api/leaderboard 200': r => r.status === 200 });
  check(http.get(`${BASE_URL}/api/leaderboard/me`, { headers: authHeaders }), { 'GET /api/leaderboard/me 200': r => r.status === 200 });
  check(http.get(`${BASE_URL}/api/groups/mine`, { headers: authHeaders }), { 'GET /api/groups/mine 200': r => r.status === 200 });

  if (data.groupId) {
    check(http.get(`${BASE_URL}/api/groups/${data.groupId}/leaderboard`, { headers: authHeaders }), {
      'GET /api/groups/{id}/leaderboard 200': r => r.status === 200,
    });
  }

  check(http.get(`${BASE_URL}/api/messages`, { headers: authHeaders }), { 'GET /api/messages 200': r => r.status === 200 });

  // ~15 iterations in 60s -> stays cleanly under every 1m rate limit bucket (60/min push, 60/min leaderboard)
  sleep(4);
}
