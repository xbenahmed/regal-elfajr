# دليل ونتائج اختبارات الحمل (Load Testing with k6)

> [!CAUTION]
> **تحذير مهم جدًا:** ممنوع تشغيل أي من اختبارات `load-tests/` على موقع الإنتاج على **MonsterASP.NET** (`*.runasp.net`) أو أي سيرفر حي. الخطة المجانية محدوديتها **256 MB RAM**، وتشغيل مئات المستخدمين الوهميين عليها هيستنزف الرام ويوقّف التطبيق على المستخدمين الفعليين. السكريبتات مزوّدة بحماية برمجية في `load-tests/lib/common.js` ترفض أي `BASE_URL` غير `localhost` أو `127.0.0.1`.

---

## ١. المتطلبات والأدوات
- أداة **[k6](https://k6.io/)** (`winget install k6 --source winget`).
- **.NET 10 SDK** و**SQL Server LocalDB** مع `sqlcmd`.
- قاعدة بيانات معزولة مؤقتة (`RegalElfajr_LoadTest`) بتتعمل وتتطبق عليها `scripts/migrate.sql` قبل التشغيل بدون المساس بقاعدة التطوير `RegalElfajr` أو أي أسرار مستخدم (`user-secrets`).

---

## ٢. محاكاة بيئة الإنتاج وسقف الـ 256 MB RAM
- السيرفر بيشتغل ببناء `Release` تحت بيئة `ASPNETCORE_ENVIRONMENT=Staging` (مش `Development` ولا `Testing`): يعني نفس مسار الإنتاج الحقيقي من حيث `CSP` و`HSTS` و`Compression` وكوكيز `__Host-rf_auth` الآمنة على HTTPS.
- لمحاكاة حد الذاكرة **256 MB** الموجود في MonsterASP.NET، السكريبت `run-load-tests.ps1` بيشغّل السيرفر بالمتغيّر الرسمي من .NET Runtime:
  ```powershell
  $env:DOTNET_GCHeapHardLimit = '0x10000000' # 256 MiB managed GC heap limit
  ```
  > **ملاحظة:** `DOTNET_GCHeapHardLimit` بيقيّد ذاكرة الـ Managed GC Heap نفسها عند 256 MiB بدقة (لدرجة إن كسر الحد ده وقت الضغط الأقصى بيطلع `OutOfMemoryException` زي السيرفر الحقيقي)، بينما إجمالي `WorkingSet` في نظام التشغيل بيشمل كمان مكتبات CLR الأصلية وذاكرة ASP.NET Core غير المدارة.

---

## ٣. طريقة تشغيل كل اختبار

### التشغيل التلقائي الكامل (موصى به)
بيجهّز `RegalElfajr_LoadTest`، يبني `Release`، يشغّل السيرفر بحد الـ 256 MB، ويسجّل استهلاك المعالج والذاكرة:
```powershell
powershell -ExecutionPolicy Bypass -File load-tests/run-load-tests.ps1 -Mode all
```
أو لتشغيل نوع واحد فقط (`smoke` | `load-limited` | `load-raw` | `breakpoint`):
```powershell
powershell -ExecutionPolicy Bypass -File load-tests/run-load-tests.ps1 -Mode smoke
```

### تشغيل كل سكريبت يدويًا (لو السيرفر المحلي شغال بالفعل على `https://localhost:5190`)
1. **`smoke.js`** — اختبار دخان (`1 VU` لمدة دقيقة) على كل المسارات العامة (SPA + Health + Push) ومسار مستخدم مسجّل (دخول، sync، لوحة الشرف، المجموعات، الرسائل):
   ```powershell
   k6 run load-tests/smoke.js
   ```
2. **`load.js` (مع Rate Limits مفعّلة)** — محاكاة واقعية مع فترات انتظار `sleep` (40% زوار + 60% مستخدمين مسجّلين بيتزامنوا ويشوفوا لوحة الشرف)، بتتدرّج `10 → 100 → 300 VUs` لإثبات إن `429` بيرجع بنظافة بدون أي `500`، وتسجيل تحذير واحد في اللوج لكل IP كل 5 دقايق عند تكرار الـ 429:
   ```powershell
   $env:EXPECT_RATE_LIMITS='1'; k6 run load-tests/load.js
   ```
3. **`load.js` (مع رفع الـ Rate Limits)** — نفس السيناريو (`10 → 100 → 300 VUs`) بعد رفع الحدود من الإعدادات لقياس القدرة الفعلية الخام للتطبيق:
   ```powershell
   $env:EXPECT_RATE_LIMITS='0'; k6 run load-tests/load.js
   ```
4. **`breakpoint.js`** — ضغط تصاعدي (`ramping-arrival-rate`) بيضاعف الطلبات في الثانية (`50 → 100 → 200 → 400 → 800 → 1600 → 3200 → 6400 → 12800 RPS`) على أسخن مسارات القراءة (`/api/leaderboard`، `/api/leaderboard/me`، `/api/groups/mine`) لحد ما يتجاوز `p95 > 1s` أو نسبة الأخطاء `> 1%`:
   ```powershell
   k6 run load-tests/breakpoint.js
   ```

---

## ٤. إزاي تقرأ النتائج (RPS · p95 · Error Rate)
- **RPS (`http_reqs`):** متوسط عدد الطلبات في الثانية التي استقبلها وردّ عليها السيرفر فعليًا.
- **p95 (`http_req_duration`):** 95% من الطلبات خلصت في الوقت ده أو أقل (المعيار المستهدف عندنا تحت الضغط الطبيعي أقل من 1000ms، والأفضل < 100ms).
- **نسبة الأخطاء:**
  - `http_req_failed`: في k6 بتشمل أي رد `>= 400` (عشان كده في اختبار `load-limited` بتكون ~94.7% لأن السيرفر بيرد `429` بحماية الـ Rate Limiting).
  - `http_5xx_rate`: مقياس مخصّص للأخطاء الحقيقية من السيرفر (`status >= 500` أو انقطاع الاتصال)، واللازم تكون دائمًا **0.00%**.
  - `http_429_total`: عدد المرات التي تدخّل فيها الـ Rate Limiter بنجاح ومنع الإغراق.

---

## ٥. جدول النتائج الفعلية (Release · `Staging` · حد GC 256 MiB)

تم القياس محليًا على بناء `Release` ضد SQL Server LocalDB (`RegalElfajr_LoadTest`) مع تفعيل `DOTNET_GCHeapHardLimit=0x10000000`:

| الاختبار | الحمل / التدرّج | إجمالي الطلبات | متوسط RPS | p95 | نسبة الأخطاء | الموارد (الذروة) | الملاحظة الرئيسية |
|---|---|---|---|---|---|---|---|
| **smoke.js** | 1 VU · 1m (حدود مفعّلة) | 198 | 3.23/s | 20.74 ms | 0.00% (0/198) | 174.3 MB WS · 64.9 MB Priv · 9.9% CPU | كل المسارات العامة والمحمية نجحت 200/204 |
| **load.js (Rate Limits ON)** | 10 → 100 → 300 VUs · 2m15s | 36,691 | 267.36/s | 1.17 ms عام / 51.74 ms للمسموح | **0.00% 5xx** · 34,558 رد 429 (94.7%) | 202.5 MB WS · 87.5 MB Priv · 19.1% CPU | رجوع `429` بنظافة + تحذير لوج واحد للـ IP في 5 دقايق |
| **load.js (Rate Limits Raised)** | 10 → 100 → 300 VUs · 2m15s | 34,936 | 245.46/s | **3.76 ms** | **0.00% أخطاء** (0/34,936) | 211.4 MB WS · 95.8 MB Priv · 54.0% CPU | صمود كامل عند 300 مستخدم متزامن تحت 256 MB |
| **breakpoint.js (Hot Reads — قبل ConcurrencyLimiter)** | 50 → 6,839 RPS مستهدف (توقف عند 1m46s) | 112,836 | 1,044.4/s فعلي (وصل لـ ~4,272 RPS بأقل من ثانية) | كسر **1,000 ms** عند 6,839 RPS مستهدف | **0.02%** (23 / 112,836) | 442.8 MB WS · 335.1 MB Priv · 201.8% CPU | أول أخطاء كانت `OutOfMemoryException` بسبب سقف الـ 256 MiB عند ~2,000 VU متزامن |
| **breakpoint.js (Hot Reads — بعد ConcurrencyLimiter = 150)** | 50 → 12,800 RPS مستهدف (اكتمل 2m02s · `exit=0`) | **286,645** | **2,339.3/s** فعلي (`1,351.9/s` نجاح `200` + `987.0/s` صدّ `503`) | **68.45 ms** عام / **76.97 ms** للـ `200` (أقصى 470.63 ms) | **0.00%** أخطاء غير متوقعة (`0 / 286,605`) · **120,944** رد `503` بـ `Retry-After` | **324.9 MB WS · 216.1 MB Priv** · 238.7% CPU | **صفر `OutOfMemoryException`** — التطبيق ظل شغالًا وثابتًا تمامًا |
| **breakpoint.js (بعد Scale Prep: `Fastest` compression + Workstation/DATAS GC)** | 50 → 12,800 RPS مستهدف (اكتمل 2m02s · `exit=0`) | **283,957** | **2,312.9/s** فعلي (`726.0/s` نجاح `200` + `1,586.9/s` صدّ `503`) | **164.8 ms** عام / **225.57 ms** للـ `200` (أقصى 428.38 ms) | **0.00%** أخطاء غير متوقعة (`0 / 283,917`) · **194,824** رد `503` بـ `Retry-After` | **331.3 MB WS · 214.5 MB Priv** · **157.1% CPU** | **صفر `OutOfMemoryException`** · انخفض CPU من 238.7% إلى **157.1%** وحجم البيانات المنقولة من 284 MB إلى **162 MB** |

### خلاصة النتيجة الهندسية
- **نقطة الانكسار قبل الحماية:** السيرفر حافظ على زمن استجابة تحت الثانية حتى تجاوز **~4,272 RPS** مستهدف؛ وتخطّى `p95` حاجز الـ **1 ثانية** عند موجة **6,839 RPS** مستهدف (بمعدل تنفيذ فعلي مستمر **1,044 req/s** عبر 2,000 VU متزامن)، حيث ظهرت أول 23 حالة فشل (`0.02%`) كـ `System.OutOfMemoryException` أثناء `SecurityStampValidator` / `AppDbContext` نتيجة الوصول لسقف `DOTNET_GCHeapHardLimit` البالغ 256 MiB.
- **حماية التزامن العالمية (`ApiConcurrencyLimit`):**
  - أضفنا `ConcurrencyLimiter` عالميًا (`Security:Concurrency:PermitLimit = 150`, `QueueLimit = 0`, `RetryAfterSeconds = 2`) قابلًا للضبط من الإعدادات، يستثني `/api/health` والمسارات الثابتة، ويعمل **قبل** `UseResponseCompression()` و`UseAuthentication()` لصدّ الطلبات الزائدة فورًا بكود **`503 Service Unavailable`** + **`Retry-After`** + جسم JSON ثابت (`zero-allocation`) قبل أي تخصيص لـ `DbContext` أو `SecurityStampValidator`.
  - في إعادة تشغيل `breakpoint.js` حتى **12,800 RPS** مستهدف، اكتمل الاختبار بنجاح (`exit=0`) مع **صفر `OutOfMemoryException`**، **`0.00%`** أخطاء غير متوقعة، **165,661** رد `200 OK`، **120,944** رد `503` نظيف كلها تحمل `Retry-After`، وتراجع الذروة في الذاكرة الخاصة من **335.1 MB** إلى **216.1 MB** (وفي `p95` من **>1,000 ms** إلى **68.45 ms**).
- **مراقبة تكرار 429 (`RateLimitWarningTracker`):** في اختبار `load-limited` رغم استقبال **34,558** رفض `429` من `127.0.0.1`، التزم اللوج بإصدار تحذير واحد فقط في نافذة الـ 5 دقايق:
  `Repeated 429 rate-limit rejections for IP 127.0.0.1 on /api/groups/mine (count: 2 in 5m)` بدون أي بيانات شخصية أو تكرار يملأ اللوج.

---

## ٦. تحليل انحدار `p95` بعد Scale Prep (68 ms → 165 ms) واختيار الإعداد الأفضل

السبب المباشر كان ضغط استجابات الـ API الصغيرة (مثل `503` وردود JSON الصغيرة < 1 KB) على كل طلب. المقارنة الكاملة تحت سقف **256 MiB GC Heap**:

| الإعداد | نوع الاختبار | إجمالي الطلبات | RPS الفعلي | p95 | أقصى زمن | الأخطاء | الذروة (WS / Priv) | البيانات | CPU |
|---|---|---|---|---|---|---|---|---|---|
| **(a)** Compression **OFF** · Workstation/DATAS | `breakpoint.js` | 285,481 | 2,327.3/s | **63.90 ms** | 285.4 ms | 0.00% | 264.1 / 147.7 MB | 195 MB | 179.5% |
| **(b)** Selective Compression (`Fastest`, > 1 KB) · Workstation/DATAS *(الافتراضي المختار)* | `breakpoint.js` | 285,025 | 2,324.0/s | **65.85 ms** | **248.5 ms** | 0.00% | **251.6 / 136.7 MB** | **191 MB** | **171.5%** |
| **(c)** Selective Compression · **Server GC** (`DOTNET_gcServer=1`) | `breakpoint.js` | 286,876 | 2,340.1/s | **26.64 ms** | **235.4 ms** | 0.00% | 319.6 / 209.8 MB | 326 MB | 249.1% |
| **(b)** على الحمل الطبيعي (300 VUs) | `load.js` | 34,908 | 245.2/s | **5.56 ms** | 294.9 ms | 0.00% | **217.9 / 97.2 MB** | 17 MB | 57.4% |

- **القرار:** الإبقاء على **(b) Selective Compression (`Fastest`, مسارات الملفات الثابتة + `/api/leaderboard` + `/api/sync`) + Workstation/DATAS GC** كافتراضي لخطة **256 MB RAM** (حتى الـ Working Set أقل من 256 MB)، وتفعيل `DOTNET_gcServer=1` فقط على الخطط الأكبر (`>= 1 GB RAM`).
