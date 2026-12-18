# Regal El-Fajr (رجال الفجر)

An offline-first Progressive Web App and full-stack platform for tracking daily Islamic worship—centered on Fajr prayer in the mosque, daily prayers, Quran pages, adhkar, and voluntary fasting—with anonymous prayer reminders, community groups, server-scoped admin tooling, and monthly Hijri leaderboards.

---

## Overview

**The problem:** Consistency with Fajr in the mosque and daily devotions often breaks down when tracking apps require accounts upfront, stall on weak connectivity, expose sensitive location data, or lack lightweight community accountability.

**Who it is for:**
- **Individual worshippers (guests & members):** Instant, private tracking on mobile or desktop—fully usable offline without signing up, with optional account sync and anonymous pre-prayer Web Push notifications.
- **Mosque & community coordinators (`Admin` / `SuperAdmin`):** Scoped aggregate group dashboards, self-serve and invite-code onboarding, anonymous template-only encouragement, and monthly Hijri honor boards—with per-member reports and platform-wide messaging restricted strictly to `SuperAdmin`.

---

## Key Features

- **Offline-First Worship Tracking:** One-tap logging for Fajr (mosque / home), remaining daily prayers, daily Quran page progress, morning/evening adhkar completion *(adhkar reader texts: content pending review)*, and voluntary fasting (`fast_white`, `fast_mon_thu`), persisted immediately in IndexedDB.
- **Guest Mode & Seamless Promotion:** Zero server requests in guest mode (aside from opt-in anonymous prayer reminders); registering later merges local logs and profile history into the user's account in a single sync pass.
- **Anonymous Pre-Prayer Web Push:** Configurable per-prayer reminder lead times (including an opt-in post-Fajr log check) using Egyptian governorate presets—no GPS coordinates, IP addresses, or worship logs stored on push subscriptions.
- **Privacy-First Groups & Encouragement-Only Messaging:** Self-serve (up to 3 created per user) and invite-code groups (`/join/{code}`) with group-name reporting. Members never see member lists or group admin names; group admins see **aggregate stats only** (counts, percentages, trends—no per-member reports, names, IDs, or inactive lists). There is **no free-form messaging** for members or group admins: members send fixed anonymous encouragement phrases from the group honor board (10/day per sender, 1/day per pair, opt-out toggle in Account) via short-lived scoped tokens, and group admins trigger a fixed anonymous nudge to inactive members once per day per group (returning only the count sent). Only the platform (`SuperAdmin`) can send free-text messages, always displayed strictly as `رجال الفجر`.
- **Hijri Monthly Rankings & Certificates:** Server-finalized global top 100 and per-group leaderboards, tie-breaking rules, symmetric client/server scoring rules, admin-configurable Hijri calendar offset (`-1` / `0` / `+1`), and client-side HTML5 Canvas appreciation certificates.
- **Arabic RTL Design System:** Light default theme with optional dark and system modes (synced across devices for signed-in accounts, kept per-device for guests) and Arabic-Indic or Latin numeral switching (`arDigits`), responsive from `360px` mobile viewports to desktop.

---

## Architecture

Single-origin deployment: ASP.NET Core serves both `/api/*` endpoints and the compiled Angular PWA (`wwwroot`), eliminating cross-origin cookie/CORS complexity and enabling Trusted Web Activity (TWA) packaging.

```mermaid
flowchart LR
  subgraph Client["Client (Angular 22 PWA)"]
    UI["Standalone Components & Signals"]
    SW["Service Worker (ngsw)"]
    IDB["IndexedDB (Dexie.js)"]
    Canvas["Certificate Renderer (Canvas)"]
    UI <--> IDB
    UI --> Canvas
    UI <--> SW
  end

  subgraph Server["ASP.NET Core (.NET 10 API)"]
    API["Controllers + Rate Limiting + CSRF Header"]
    Scope["IGroupScope & DB Policy Auth"]
    Sync["LogSyncService (LWW Merge)"]
    Rank["RankingService & HijriCalendar"]
    PushBg["PushReminderService (BackgroundService)"]
    FinalBg["RankingFinalizerService (BackgroundService)"]
    API --> Scope
    API --> Sync
    API --> Rank
    PushBg --> WebPush["Web Push Providers (FCM / Mozilla / Apple)"]
    FinalBg --> Rank
  end

  subgraph Shared["Shared Static Assets"]
    Tables["governorates.json, push-reminders.json, umalqura.json"]
  end

  DB[("SQL Server (EF Core + Identity)")]

  Client -- "HTTPS + HttpOnly Cookie (__Host-rf_auth)" --> API
  WebPush -- "Encrypted Push Payload" --> SW
  Sync --> DB
  Rank --> DB
  Scope --> DB
  PushBg --> DB
  Tables --> Client
  Tables --> Server
```

---

## Tech Stack

| Layer | Technology | Rationale |
|---|---|---|
| **Backend API** | ASP.NET Core (.NET 10 LTS), EF Core 10 | Long-term support, strong typing, built-in rate limiting, Data Protection, and `BackgroundService` hosting |
| **Database** | SQL Server | Relational integrity for user logs, composite constraints, group memberships, and finalized monthly ledgers |
| **Authentication** | ASP.NET Core Identity + `__Host-rf_auth` Cookie | `HttpOnly`, `SameSite=Lax`, `Secure` cookies avoid token storage in `localStorage` on a same-origin host |
| **Frontend** | Angular 22 (standalone + signals), `@angular/pwa` | Fine-grained reactivity for offline state, lazy-loaded admin bundles, and built-in Service Worker caching |
| **Local Storage** | IndexedDB via Dexie.js | Structured client-side persistence so reads and writes succeed immediately offline |
| **Prayer & Hijri Math** | `adhan` (JS) + C# port; shared `umalqura.json` | Zero runtime network calls; shared fixture and calendar table enforce client/server parity |
| **Push Notifications** | Web Push (VAPID P-256) + `WebPush` NuGet | Standards-based browser notifications with custom `Urgency` and `Topic` headers via `HttpClient` |
| **Testing** | xUnit, `WebApplicationFactory`, Vitest, Playwright | Fast in-memory SQLite integration tests plus full-stack E2E tests against SQL Server LocalDB |

---

## Engineering Highlights

- **Offline-First Sync with Last-Write-Wins:** All edits commit locally to IndexedDB first. `LogSyncService` (`POST /api/sync`) merges batches of daily logs using per-`(Date, HabitKey)` `UpdatedAt` timestamps, rejects out-of-window mutations, synchronizes profile edits independently, and preserves a cursor for incremental pulls.
- **Role-Based Access, Privacy Lockdown & Server-Side Group Scoping:** Admin rights (`AdminArea`, `SuperAdminOnly`) are evaluated against database records per request rather than trusting cookie claims alone, with immediate role revocation and `SecurityStamp` rotation when a user stops managing groups. Every admin query starts from `IGroupScope` / `ScopeQueries`: non-`SuperAdmin` endpoints expose aggregate counts only, never return `SuperAdmin` identity or role strings (neutral `capabilities` flags), and clip all historical views at `JoinedOn`. Free-text messaging (`SuperAdminOnly`) always displays `رجال الفجر` as the sender.
- **Anonymous Template-Only Encouragement & Scoped Tokens:** Encouragement phrases are seeded server-side (`SuperAdmin` manages add/edit/disable) and sent through short-lived (6-hour) `IDataProtector` tokens bound to `(groupId, HijriYear, HijriMonth, userId)` so tokens cannot be reused across groups or months or linked between boards. User-submitted group reports enforce unresolved deduplication plus a 5/user/day cap.
- **Security & Overload Protection:** Every unsafe `/api` endpoint requires an `X-Requested-With: XMLHttpRequest` header with no CORS allowed (`SameSite=Lax`, `__Host-rf_auth` cookie). Endpoints are deny-by-default (`FallbackPolicy`), protected by a global `ConcurrencyLimiter` before auth/compression (shedding overload with `503` + `Retry-After` to stay under the 256 MB RAM ceiling), CGNAT-friendly per-IP rate limiters (`register` 30/hr, `login` 120/5m) paired with per-user buckets and repeated-429 warning aggregation, account lockouts (5 failed logins / 15m), in-memory recovery-code throttling, strict CSP (`object-src 'none'`, `frame-ancestors 'none'`, zero inline scripts), HSTS, and direct IIS remote IP handling.
- **Hijri Month Rankings with Shared Umm al-Qura Table:** Because `.NET UmAlQuraCalendar` and ICU `Intl` diverge on later Hijri years, both client (`HijriService`) and server (`HijriCalendar` embedded resource) consume one shared lookup table (`src/shared/umalqura.json`, 1440–1500 AH) with `-1`/`0`/`+1` admin offset applied symmetrically, shared scoring rules (including `fast_white` enforced exclusively on Hijri days 13–15), and automated ledger finalization (`RankingFinalizerService`).
- **Web Push & Installable PWA UX:** `PushReminderService` calculates per-governorate prayer windows (Egyptian General Authority of Survey method, Shafi'i Asr) using in-memory day caches, skips stale reminders past TTL, honors post-Fajr logging state (`FajrLoggedOn`), and prunes dead endpoints (`404`/`410`). Chrome/Edge install prompts are captured via `beforeinstallprompt` (dismissible card on Today + install option on Account), and new Service Worker updates display a reload toast rather than reloading unexpectedly.

---

## Testing

All automated suites run locally without touching developer secrets:

| Suite | Runner | Scope | Latest Result |
|---|---|---|---|
| **Backend Integration & Unit** | `dotnet test` (xUnit + `WebApplicationFactory` on SQLite in-memory) | Domain rules, prayer/Hijri parity vectors, auth & lockout, CGNAT rate limits, concurrency 503 shedding, `IGroupScope` isolation, self-serve groups, encouragement-only privacy & token scoping, group reports, seeder password safety, sync merge, rankings, push scheduler | **433 passed**, 0 failed, 0 skipped |
| **Frontend Unit** | `npm test -- --watch=false` (Angular + Vitest) | Habit rules, offline queue & sync merge, stats/streak calculations, Hijri table & point vectors, guards, interceptors, PWA install/SW lifecycle, services | **41 files / 269 passed**, 0 failed |
| **End-to-End** | `npm run e2e` (Playwright against live API + SQL Server LocalDB `_E2E`) | `360x740` mobile and `1280x800` desktop viewports: console/page errors, `securitypolicyviolation` CSP enforcement, horizontal overflow, form validation, theme toggle & sync, self-serve group flow, anonymous encouragement & opt-out privacy flow, guest/auth/admin routes, Service Worker offline navigation | **70 passed**, 12 skipped (`SCREENS=1`) + `privacy-flow.e2e.ts` **1 passed** |

---

## Screenshots

Captured with Playwright across `360x740` mobile and `1280x800` desktop viewports in both light (default) and dark themes:

### Mobile (`360px`)

| Screen | Light | Dark |
|---|---|---|
| **Today** | ![Today Mobile Light](docs/screenshots/today-mobile-light.png) | ![Today Mobile Dark](docs/screenshots/today-mobile-dark.png) |
| **Progress** | ![Progress Mobile Light](docs/screenshots/progress-mobile-light.png) | ![Progress Mobile Dark](docs/screenshots/progress-mobile-dark.png) |
| **Honor Board** | ![Honor Mobile Light](docs/screenshots/honor-mobile-light.png) | ![Honor Mobile Dark](docs/screenshots/honor-mobile-dark.png) |
| **Groups** | ![Groups Mobile Light](docs/screenshots/groups-mobile-light.png) | ![Groups Mobile Dark](docs/screenshots/groups-mobile-dark.png) |
| **Admin Rankings** | ![Admin Rankings Mobile Light](docs/screenshots/admin-rankings-mobile-light.png) | ![Admin Rankings Mobile Dark](docs/screenshots/admin-rankings-mobile-dark.png) |

### Desktop (`1280px`)

| Screen | Light | Dark |
|---|---|---|
| **Today** | ![Today Desktop Light](docs/screenshots/today-desktop-light.png) | ![Today Desktop Dark](docs/screenshots/today-desktop-dark.png) |
| **Progress** | ![Progress Desktop Light](docs/screenshots/progress-desktop-light.png) | ![Progress Desktop Dark](docs/screenshots/progress-desktop-dark.png) |
| **Honor Board** | ![Honor Desktop Light](docs/screenshots/honor-desktop-light.png) | ![Honor Desktop Dark](docs/screenshots/honor-desktop-dark.png) |
| **Groups** | ![Groups Desktop Light](docs/screenshots/groups-desktop-light.png) | ![Groups Desktop Dark](docs/screenshots/groups-desktop-dark.png) |
| **Admin Rankings** | ![Admin Rankings Desktop Light](docs/screenshots/admin-rankings-desktop-light.png) | ![Admin Rankings Desktop Dark](docs/screenshots/admin-rankings-desktop-dark.png) |

---

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js](https://nodejs.org/) (LTS) and npm
- SQL Server / SQL Server LocalDB (`(localdb)\MSSQLLocalDB` on Windows)
- EF Core CLI (`dotnet tool install --global dotnet-ef`) for applying migrations

### Configure User Secrets

Never store credentials in `appsettings*.json`. Set required secrets in `dotnet user-secrets`:

```powershell
# 1. Database connection string (required)
dotnet user-secrets set "ConnectionStrings:Default" "Server=(localdb)\MSSQLLocalDB;Database=RegalElfajr;Trusted_Connection=True;TrustServerCertificate=True" --project src/RegalElfajr.Api

# 2. Initial SuperAdmin account created once on startup (never overwrites an existing password; change it in Account after first sign-in)
dotnet user-secrets set "SuperAdmin:Email" "admin@example.com" --project src/RegalElfajr.Api
dotnet user-secrets set "SuperAdmin:Password" "Replace-With-Strong-Password!" --project src/RegalElfajr.Api
dotnet user-secrets set "SuperAdmin:DisplayName" "Admin" --project src/RegalElfajr.Api

# 3. VAPID P-256 keys for Web Push reminders (optional; leave unset to run without push)
dotnet user-secrets set "Push:PublicKey" "<base64url-vapid-public-key>" --project src/RegalElfajr.Api
dotnet user-secrets set "Push:PrivateKey" "<base64url-vapid-private-key>" --project src/RegalElfajr.Api
dotnet user-secrets set "Push:Subject" "mailto:contact@example.com" --project src/RegalElfajr.Api
```

### Migrate Database & Run

```powershell
# Apply EF Core migrations
dotnet ef database update --project src/RegalElfajr.Api

# Terminal 1: Run ASP.NET Core API
dotnet run --project src/RegalElfajr.Api

# Terminal 2: Install dependencies and run Angular dev server (with API proxy)
cd src/RegalElfajr.Web
npm install
npm start
```

### Run Verification Suites

```powershell
# Backend build & tests
dotnet build
dotnet test --no-build

# Frontend build, unit tests, and Playwright E2E
cd src/RegalElfajr.Web
npm run build
npm test -- --watch=false
npm run e2e
```

---

## Project Structure

```text
regal-elfajr/
├── docs/
│   ├── content/              # Sacred texts catalog (Quran, hadith, dua; adhkar pending review)
│   ├── design/               # Design tokens & static screen references (light/dark)
│   ├── screenshots/          # Captured light/dark mobile (360px) & desktop (1280px) screenshots
│   ├── DECISIONS.md          # Architecture & engineering decision log
│   ├── DEPLOY-MONSTERASP.md  # Step-by-step free-tier deployment guide (MonsterASP.NET)
│   ├── DEPLOY-SECURITY.md    # Application & IIS security configuration guide
│   ├── LOAD-TESTING.md       # Local k6 load-test guide and benchmark results
│   └── PRD.md                # Product requirements specification
├── load-tests/               # Local-only k6 scripts (smoke, load, breakpoint) and runner
├── scripts/
│   ├── publish.ps1           # Release build pipeline (Angular + ASP.NET Core -> publish/)
│   └── migrate.sql           # Idempotent EF Core SQL Server migration script
├── src/
│   ├── shared/               # Embedded/imported JSON tables (governorates, reminders, umalqura)
│   ├── RegalElfajr.Api/      # .NET 10 Web API (vertical-slice Features/, Domain/, Data/, Migrations/)
│   └── RegalElfajr.Web/      # Angular 22 PWA (core/, features/, shared/, e2e/)
└── tests/
    └── RegalElfajr.Tests/    # xUnit integration & domain test suites + parity vector fixtures
```

---

## Roadmap

- **Completed (M0–M4):** Guest offline PWA, prayer-time engine & Web Push reminders, Identity accounts + offline LWW sync + recovery codes, server-scoped groups & admin dashboard, Hijri monthly rankings, congratulations, and canvas appreciation certificates.
- **Planned (M5):** Seasonal Ramadan mode, dedicated white-days (`13–15 AH`) fasting reminders, and Android Trusted Web Activity (TWA) packaging.

---

## License

Released under the [MIT License](LICENSE).

## Author

**Mohamed Ben Ahmed** — [LinkedIn](https://www.linkedin.com/in/xbenahmed)

---

## نبذة بالعربية

**رجال الفجر** تطبيق ويب تقدمي (PWA) ومنصة متكاملة لمتابعة صلاة الفجر في المسجد والورد اليومي من الصلوات والقرآن والأذكار والصيام، يعمل دون اتصال بالإنترنت مع مزامنة آمنة وتذكيرات إشعارات قبل الصلاة دون تتبّع للموقع. يتضمن التطبيق مجموعات بخصوصية مشدّدة (إحصائيات مجمّعة فقط للمشرفين وتشجيع بعبارات جاهزة بدون أسماء أو رسائل حرة بين المستخدمين) ولوحات شرف شهرية وفق التقويم الهجري وشهادات تقدير رقمية.
