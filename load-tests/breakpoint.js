import http from 'k6/http';
import { check } from 'k6';
import { Counter, Rate } from 'k6/metrics';
import { API_HEADERS, BASE_URL, extractAuthCookie, registerAccount, testPassword, todayCairoKey } from './lib/common.js';

const RUN_ID = Date.now().toString(36);
const POOL_SIZE = Number(__ENV.POOL_SIZE || 20);
const http503Total = new Counter('http_503_total');
const http503WithRetryAfter = new Counter('http_503_retry_after_ok');
const httpUnexpectedErrRate = new Rate('http_unexpected_error_rate');
const http200Total = new Counter('http_200_total');

export const options = {
  insecureSkipTLSVerify: true,
  setupTimeout: '90s',
  scenarios: {
    hot_reads: {
      executor: 'ramping-arrival-rate',
      startRate: 50,
      timeUnit: '1s',
      preAllocatedVUs: 250,
      maxVUs: 2000,
      stages: [
        { duration: '15s', target: 100 },
        { duration: '15s', target: 200 },
        { duration: '15s', target: 400 },
        { duration: '15s', target: 800 },
        { duration: '15s', target: 1600 },
        { duration: '15s', target: 3200 },
        { duration: '15s', target: 6400 },
        { duration: '15s', target: 12800 },
      ],
    },
  },
  thresholds: {
    http_req_duration: [{ threshold: 'p(95)<1000', abortOnFail: false }],
    http_unexpected_error_rate: [{ threshold: 'rate<0.01', abortOnFail: true, delayAbortEval: '5s' }],
  },
};

export function setup() {
  const password = testPassword(RUN_ID);
  const cookies = [];

  for (let i = 0; i < POOL_SIZE; i++) {
    const email = `bp-${RUN_ID}-${i}@load.test`;
    const reg = registerAccount(email, password, `سابق ${i}`);
    if (reg.status === 201) {
      const cookie = extractAuthCookie(reg);
      if (cookie) {
        http.post(
          `${BASE_URL}/api/sync`,
          JSON.stringify({
            cursor: null,
            timeZone: 'Africa/Cairo',
            profile: null,
            logs: [{ date: todayCairoKey(), habitKey: 'fajr', value: 2, updatedAt: new Date().toISOString() }],
          }),
          { headers: { ...API_HEADERS, Cookie: cookie } },
        );
        cookies.push(cookie);
      }
    }
  }

  if (cookies.length === 0) {
    throw new Error('breakpoint setup could not seed authenticated sessions');
  }
  return { cookies };
}

export default function (data) {
  const cookie = data.cookies[(__VU + __ITER) % data.cookies.length];
  const pick = __ITER % 3;
  let res;
  if (pick === 0) {
    res = http.get(`${BASE_URL}/api/leaderboard`, { headers: { Cookie: cookie } });
  } else if (pick === 1) {
    res = http.get(`${BASE_URL}/api/leaderboard/me`, { headers: { Cookie: cookie } });
  } else {
    res = http.get(`${BASE_URL}/api/groups/mine`, { headers: { Cookie: cookie } });
  }
  if (res.status === 200) {
    http200Total.add(1);
    httpUnexpectedErrRate.add(0);
  } else if (res.status === 503) {
    http503Total.add(1);
    if (res.headers['Retry-After']) {
      http503WithRetryAfter.add(1);
    }
    httpUnexpectedErrRate.add(0);
  } else {
    httpUnexpectedErrRate.add(1);
  }

  check(res, {
    'hot read 200 or clean 503': r => r.status === 200 || (r.status === 503 && !!r.headers['Retry-After']),
  });
}
