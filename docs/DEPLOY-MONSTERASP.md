# دليل النشر على استضافة MonsterASP.NET (الخطة المجانية)

> **حدود الخطة المجانية في MonsterASP.NET:**
> - الذاكرة (RAM): **256 MB**
> - قاعدة بيانات SQL Server واحدة: **1 GB**
> - نطاق فرعي مجاني: `*.runasp.net` (اتصال مباشر على IIS بدون proxy خارجي)

---

## ١. إنشاء الموقع وقاعدة البيانات من لوحة التحكم

1. أنشئ حسابًا على **MonsterASP.NET** واختر الخطة المجانية.
2. أنشئ موقع **ASP.NET Core (.NET 10)** جديد؛ ستحصل على نطاق فرعي مثل `https://yourapp.runasp.net`.
3. أنشئ قاعدة بيانات **SQL Server** واحدة (1 GB) واحتفظ ببيانات الاتصال: اسم الخادم (`Server`), اسم القاعدة (`Database`), اسم المستخدم (`User Id`), وكلمة المرور (`Password`).

---

## ٢. تجهيز ملفات النشر وسكربت قاعدة البيانات محليًا

من جذر المستودع على جهازك:

```powershell
# ١. بناء الواجهة + نشر الـAPI في مجلد publish/
.\scripts\publish.ps1

# ٢. (عند الحاجة لتحديث السكربت) توليد سكربت الترحيل المتكرر (idempotent)
dotnet ef migrations script --idempotent --project src/RegalElfajr.Api --output scripts/migrate.sql
```

- مخرجات النشر ستكون جاهزة في المجلد `publish/` (ويضم ملفات الـPWA داخل `wwwroot/`).
- الملف [`scripts/migrate.sql`](../scripts/migrate.sql) آمن لإعادة التشغيل (`idempotent`) ويحتوي جميع جداول التطبيق بما فيها `DataProtectionKeys`.

---

## ٣. تشغيل سكربت قاعدة البيانات

1. افتح لوحة قاعدة البيانات في MonsterASP (أو اتصل عبر **SSMS / Azure Data Studio** ببيانات SQL Server الممنوحة من اللوحة).
2. نفّذ محتوى الملف `scripts/migrate.sql` بالكامل على قاعدة البيانات المنشأة.
3. تأكد من ظهور جدول `__EFMigrationsHistory` ووجود جميع الترحيلات (`Initial` حتى `AddRankings`).

---

## ٤. ضبط متغيرات البيئة (Environment Variables) من لوحة الاستضافة

**لا ترفع أي كلمة سر أو مفتاح داخل `appsettings*.json`.** أضف المتغيرات التالية داخل إعدادات الموقع (**Environment Variables / Application Settings**):

| المتغير | القيمة / الملاحظة |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__Default` | سلسلة اتصال SQL Server من اللوحة (`Encrypt=True;TrustServerCertificate=False;...`) |
| `SuperAdmin__Email` | البريد الإلكتروني لحساب السوبر أدمن الأول |
| `SuperAdmin__Password` | كلمة مرور قوية لحساب السوبر أدمن *(يُستحسن حذفها بعد أول دخول وتأسيس الحساب)* |
| `SuperAdmin__DisplayName` | الاسم الظاهر للسوبر أدمن (اختياري) |
| `Push__PublicKey` | المفتاح العام VAPID P-256 لإشعارات Web Push |
| `Push__PrivateKey` | المفتاح الخاص VAPID (سرّي) |
| `Push__Subject` | بريد التواصل بصيغة `mailto:admin@example.com` |
| `AllowedHosts` | النطاق الخاص بك مثل `yourapp.runasp.net` |

*(اختياري)* إذا احتجت تغيير حدود الطلبات أو تشخيص CSP مؤقتًا، استخدم `Security__RateLimits__register__PermitLimit` أو `Security__CspReportOnly=true`.

---

## ٥. رفع ملفات `publish/` وتفعيل HTTPS

1. ارفع جميع محتويات مجلد `publish/` إلى مجلد الموقع الجذري (`wwwroot` / root app directory في MonsterASP عبر FTP أو File Manager).
2. في الخطة المجانية، قد يكون HTTP فقط مفعّلًا افتراضيًا على `*.runasp.net`. افتح **Support Ticket** في لوحة MonsterASP واطلب تفعيل شهادة **SSL / HTTPS** المجانية على نطاقك الفرعي `*.runasp.net` (مطلوب لعمل الكوكيز `__Host-rf_auth` والـService Worker وWeb Push).
3. تأكد أن حجم الذاكرة تحت **256 MB**؛ تم تفعيل `PersistKeysToDbContext` بحيث تبقى جلسات تسجيل الدخول محفوظة داخل SQL Server عند إعادة تشغيل التطبيق (`DataProtectionKeys`).

---

## ٦. إبقاء الموقع والمهام الخلفية نشطة (`cron-job.org`)

تضع الاستضافة المجانية الموقع في وضع السكون بعد فترة خمول، مما يوقف `PushReminderService` و`RankingFinalizerService` إذا لم يصله أي طلب:

1. أنشئ حسابًا مجانيًا على [cron-job.org](https://cron-job.org).
2. أضف مهمة جديدة (**Create Cronjob**) تشير إلى:
   - **URL:** `https://yourapp.runasp.net/api/health`
   - **Schedule:** كل **5 دقائق** (`*/5 * * * *`)
   - **Method:** `GET` (نقطة الفحص `/api/health` معفاة من فحص `X-Requested-With` وتُرجع `200 OK`).

---

## ٧. فحص ما بعد النشر

1. افتح `https://yourapp.runasp.net/api/health` وتأكد من عودة `{ "status": "ok" }`.
2. سجّل الدخول بحساب السوبر أدمن المضبوط في `SuperAdmin__Email`، ثم **غيّر كلمة المرور فورًا من صفحة «حسابي ← تغيير كلمة المرور»**. الإعداد `SuperAdmin__Password` يُستخدم فقط لإنشاء الحساب لأول مرة ولا يعيد ضبط كلمة المرور عند إعادة التشغيل أبدًا.
3. اختبر المزامنة (`/today`) والإشعارات (`/account`) ولوحة الشرف (`/honor`)، واحذف `SuperAdmin__Password` من متغيرات البيئة بعد تأكيد إنشاء الحساب وتغيير كلمة المرور.
