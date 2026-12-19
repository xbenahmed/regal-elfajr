# قائمة خطوات الرفع على MonsterASP.NET (الخطة المجانية)

1. **إنشاء الموقع وقاعدة البيانات في لوحة MonsterASP:**
   - أنشئ موقع **.NET 10** جديد (يأخذ نطاق `*.runasp.net`، حد **256 MB RAM**).
   - أنشئ قاعدة بيانات **SQL Server** مجانية (حد **1 GB**) وانسخ سلسلة الاتصال كاملة (`Encrypt=True;TrustServerCertificate=False;...`).

2. **توليد مفاتيح VAPID محليًا (بدون حفظها في المستودع):**
   شغّل هذا الأمر في PowerShell على جهازك، وانسخ القيم مباشرة إلى متغيرات البيئة في اللوحة ثم أغلق النافذة:
   ```powershell
   $e = [System.Security.Cryptography.ECDsa]::Create([System.Security.Cryptography.ECCurve+NamedCurves]::nistP256)
   $p = $e.ExportParameters($true); $e.Dispose()
   $pub = [byte[]](@(0x04) + $p.Q.X + $p.Q.Y)
   $b64 = { param([byte[]]$b) [Convert]::ToBase64String($b).TrimEnd('=').Replace('+','-').Replace('/','_') }
   "Push__PublicKey  = " + (& $b64 $pub)
   "Push__PrivateKey = " + (& $b64 $p.D)
   ```

3. **ضبط متغيرات البيئة (Environment Variables) في لوحة MonsterASP:**

   | الاسم | القيمة المطلوبة |
   |---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__Default` | سلسلة اتصال SQL Server من اللوحة |
   | `SuperAdmin__Email` | البريد الإلكتروني لحساب السوبر أدمن الأول |
   | `SuperAdmin__Password` | كلمة مرور قوية جدًا (**تُستخدم لإنشاء الحساب أول مرة فقط**؛ لا تعيد ضبط كلمة المرور عند إعادة التشغيل) |
   | `SuperAdmin__DisplayName` | الاسم الظاهر للسوبر أدمن (اختياري) |
   | `Push__PublicKey` | المفتاح العام VAPID (من الخطوة 2) |
   | `Push__PrivateKey` | المفتاح الخاص VAPID (سرّي، من الخطوة 2) |
   | `Push__Subject` | بريد تواصل بصيغة `mailto:admin@example.com` |
   | `Push__DispatchKey` | مفتاح عشوائي طويل (32+ حرف) لحماية `POST /api/push/dispatch`؛ بدونه يرجع المسار `404` |
   | `Push__DiagnosticLogPath` | اختياري: مسار ملف سجل تحذيرات/أخطاء الإشعارات (حد أقصى 1 MB، بدون بيانات شخصية) مثل `App_Data/push-diag.log` |
   | `Database__QuotaMb` | `1024` (حد التنبيه في لوحة السوبر أدمن: 70% تنبيه، 90% حرج) |
   | `Compression__Enabled` | `true` (اختياري، مفعّل افتراضيًا للمسارات الكبيرة فقط) |
   | `Compression__MinSizeBytes` | `1024` (اختياري، الافتراضي `1024`) |
   | `DOTNET_gcServer` | `0` (اختياري؛ الافتراضي Workstation/DATAS المناسب لـ 256 MB RAM) |

4. **تشغيل سكريبت قاعدة البيانات:**
   - افتح أداة SQL في لوحة MonsterASP (أو SSMS على سلسلة الاتصال).
   - شغّل ملف [`scripts/migrate.sql`](../scripts/migrate.sql) كاملًا (idempotent — آمن للتشغيل أكثر من مرة ويشمل كل الهجرات حتى `AddPushReliabilityAndAzkar`).

5. **رفع مجلد `publish/`:**
   - تأكد من عدم وجود أي ملفات أسرار (`appsettings.*.local.json`، `*.pfx`، `*.key`).
   - ارفع محتويات المجلد `publish/` (الذي ولّده `scripts/publish.ps1`) إلى مجلد الموقع (`wwwroot` مدمج داخله).

6. **تفعيل HTTPS من اللوحة:**
   - فعّل شهادة SSL / HTTPS من لوحة MonsterASP (أو افتح تذكرة دعم إن لم تكن مفعّلة تلقائيًا) وتأكد أن التحويل إلى `https://` يعمل.

7. **إعداد مهام cron-job.org:**
   - **إبقاء الموقع نشطًا:** `GET https://<your-site>.runasp.net/api/health` كل **5 دقائق**.
   - **إرسال الإشعارات المجدولة:** `POST https://<your-site>.runasp.net/api/push/dispatch` كل **دقيقة** (1 min)، مع إضافة الهيدر:
     `X-Dispatch-Key: <نفس قيمة Push__DispatchKey>`
     وهيدر `X-Requested-With: XMLHttpRequest` (مطلوب لجميع طلبات POST على `/api`).
     (يمكن ضبط `GraceMinutes` إلى `15` لو استخدمت كل 5 دقائق بدل كل دقيقة.)

8. **قائمة اختبار التشغيل السريع (Smoke Test):**
   - [ ] فتح `https://<your-site>.runasp.net/api/health` والتأكد من `{"status":"ok"}`.
   - [ ] فتح الموقع والتأكد من تحميل الواجهة بدون أخطاء في الـ Console أو CSP.
   - [ ] تسجيل الدخول بحساب السوبر أدمن وتغيير كلمة المرور فورًا من **«حسابي ← تغيير كلمة المرور»**، ثم حذف `SuperAdmin__Password` من متغيرات البيئة.
   - [ ] تسجيل حساب جديد والتأكد من إظهار كود الاسترجاع.
   - [ ] تسجيل صلاة الفجر في المسجد والتأكد من نجاح المزامنة (`/today`).
   - [ ] تفعيل إشعارات الصلاة وإرسال إشعار تجريبي (`/account`).
   - [ ] التحقق من ظهور زر تثبيت التطبيق (`beforeinstallprompt`) في Chrome/Edge على الموبايل.
