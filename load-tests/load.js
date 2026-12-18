import http from 'k6/http';
import { check, sleep } from 'k6';
import { Counter, Rate } from 'k6/metrics';
import { API_HEADERS, BASE_URL, extractAuthCookie, testPassword, todayCairoKey } from './lib/common.js';

const RATE_LIMITS_ON = __ENV.EXPECT_RATE_LIMITS === '1';
const POOL_SIZE = Number(__ENV.POOL_SIZE || (RATE_LIMITS_ON ? 10 : 180));
const RUN_ID = Date.now().toString(36);

export const rateLimitedCount = new Counter('http_429_total');
export const serverErrors = new Rate('http_5xx_rate');

export const options = {
  insecureSkipTLSVerify: true,
  setupTimeout: '120s',
  stages: [
    { duration: '15s', target: 10 },
    { duration: '30s', target: 100 },
    { duration: '45s', target: 300 },
    { duration: '30s', target: 300 },
    { duration: '15s', target: 0 },
  ],
  thresholds: RATE_LIMITS_ON
    ? {
        http_5xx_rate: ['rate==0'],
        http_429_total: ['count>0'],
      }
    : {
        http_5xx_rate: ['rate==0'],
        http_req_failed: ['rate<0.02'],
        http_req_duration: ['p(95)<1500'],
      },
};

export function setup() {
  const password = testPassword(RUN_ID);
  const accounts = [];
  const batchSize = RATE_LIMITS_ON ? 10 : 20;

  for (let start = 0; start < POOL_SIZE; start += batchSize) {
    const reqs = [];
    const end = Math.min(start + batchSize, POOL_SIZE);
    for (let i = start; i < end; i++) {
      const email = `load-${RUN_ID}-${i}@load.test`;
      reqs.push([
        'POST',
        `${BASE_URL}/api/auth/register`,
        JSON.stringify({
          email,
          password,
          profile: {
            displayName: `عضو ${i}`,
            avatarKey: 'av1',
            governorate: 'cairo',
            enabledHabits: ['fajr', 'dhuhr', 'quran'],
            quranGoal: 5,
            showOnLeaderboard: true,
            theme: 'light',
          },
        }),
        { headers: API_HEADERS },
      ]);
    }
    const responses = http.batch(reqs);
    for (let j = 0; j < responses.length; j++) {
      const res = responses[j];
      if (res.status === 201) {
        const cookie = extractAuthCookie(res);
        accounts.push({ email: `load-${RUN_ID}-${start + j}@load.test`, password, cookie });
      }
    }
  }

  if (accounts.length === 0) {
    throw new Error('setup failed to register any test accounts');
  }
  return { accounts };
}

function recordOutcome(res, label) {
  if (res.status === 429) {
    rateLimitedCount.add(1);
  }
  serverErrors.add(res.status === 0 || res.status >= 500);
  check(res, {
    [`${label}: clean status`]: r =>
      RATE_LIMITS_ON ? (r.status >= 200 && r.status < 300) || r.status === 429 || r.status === 409 : (r.status >= 200 && r.status < 300) || r.status === 409,
  });
}

let sessionCookie = null;

export default function (data) {
  // 40% guest visitors opening SPA + public endpoints; 60% signed-in users syncing & checking honor board
  const isGuest = (__VU % 5) < 2;

  if (isGuest) {
    recordOutcome(http.get(`${BASE_URL}/`), 'guest GET /');
    sleep(0.5);
    recordOutcome(http.get(`${BASE_URL}/api/health`), 'guest GET /api/health');
    const pk = http.get(`${BASE_URL}/api/push/public-key`);
    if (pk.status === 429) rateLimitedCount.add(1);
    serverErrors.add(pk.status === 0 || pk.status >= 500);
    sleep(1 + (Math.random() * 1));
    return;
  }

  const acct = data.accounts[(__VU - 1) % data.accounts.length];
  if (!sessionCookie) {
    if (acct.cookie && (__VU - 1) < data.accounts.length) {
      sessionCookie = acct.cookie;
    } else {
      const loginRes = http.post(
        `${BASE_URL}/api/auth/login`,
        JSON.stringify({ email: acct.email, password: acct.password }),
        { headers: API_HEADERS },
      );
      recordOutcome(loginRes, 'login');
      const extracted = extractAuthCookie(loginRes);
      if (extracted) sessionCookie = extracted;
    }
  }

  const headers = sessionCookie ? { ...API_HEADERS, Cookie: sessionCookie } : API_HEADERS;
  const syncRes = http.post(
    `${BASE_URL}/api/sync`,
    JSON.stringify({
      cursor: null,
      timeZone: 'Africa/Cairo',
      profile: null,
      logs: [{ date: todayCairoKey(), habitKey: 'fajr', value: 2, updatedAt: new Date().toISOString() }],
    }),
    { headers },
  );
  recordOutcome(syncRes, 'sync');
  sleep(1);

  recordOutcome(http.get(`${BASE_URL}/api/leaderboard`, { headers }), 'leaderboard');
  recordOutcome(http.get(`${BASE_URL}/api/leaderboard/me`, { headers }), 'leaderboard/me');
  sleep(0.5);

  recordOutcome(http.get(`${BASE_URL}/api/groups/mine`, { headers }), 'groups/mine');
  sleep(1);
}
