# رجال الفجر — دليل الأمان والتشغيل على IIS

> يوضّح هذا الدليل طبقات الحماية المدمجة داخل التطبيق، والمتطلبات اللازمة عند تشغيله على استضافة IIS (مثل MonsterASP.NET).

---

## ١. طبقات الحماية داخل التطبيق

- **العزل من الخادم (`IGroupScope`):** جميع صلاحيات الأدمن تُتحقّق من قاعدة البيانات مع كل طلب (`AdminArea` / `SuperAdminOnly`).
- **الحماية من CSRF بدون CORS:** أي طلب غير آمن (`POST`, `PUT`, `DELETE`) إلى `/api/*` يتطلب ترويسة `X-Requested-With: XMLHttpRequest` (باستثناء `/api/health`) مع كوكي `__Host-rf_auth` بخواص `HttpOnly` و`SameSite=Lax` و`Secure`.
- **ترويسات الأمان (`SecurityHeaders`):**
  - `Content-Security-Policy`: منع السكربتات المضمّنة (`object-src 'none'`, `frame-ancestors 'none'`).
  - `Strict-Transport-Security`: سنة واحدة على HTTPS.
  - `Permissions-Policy`: `geolocation=(self), camera=(), microphone=(), payment=()`.
- **مكافحة التخمين والاختراق:**
  - قفل الحساب (`Lockout`) بعد ٥ محاولات دخول خاطئة لمدة ١٥ دقيقة.
  - تحديد محاولات كود الاسترجاع في الذاكرة (٥ محاولات لكل بريد+IP / ١٥ دقيقة، و٢٠ محاولة لكل بريد يوميًا).
  - حدود سرعة (`Rate Limiting`) تراعي شبكات المحمول المصرية (CGNAT): `global` ١٠٠٠ طلب/دقيقة، `login` ١٢٠ طلب/٥ دقائق لكل IP، `register` ٣٠ طلب/ساعة لكل IP، وحدود مستقلة لكل مستخدم على `/api/sync` و`/api/groups` و`/api/leaderboard` و`/api/admin`.

---

## ٢. عنوان العميل الحقيقي (IIS)

يعتمد التطبيق مباشرةً على `HttpContext.Connection.RemoteIpAddress` كما يمرّره IIS بدون قبول ترويسات وكيل خارجية (`X-Forwarded-For` غير مفعّلة). تأكّد أن الخادم لا يعمل خلف Reverse Proxy غير موثوق يغطّي عنوان العميل.

---

## ٣. متغيرات البيئة المطلوبة (Environment Variables)

لا تضع أي أسرار أو كلمات مرور داخل `appsettings*.json` أو Git. أضفها في لوحة الاستضافة أو `dotnet user-secrets` محليًا:

- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__Default` = سلسلة الاتصال بقاعدة البيانات (سرّي)
- `SuperAdmin__Email` = البريد الإلكتروني للسوبر أدمن عند أول تشغيل
- `SuperAdmin__Password` = كلمة مرور قوية للسوبر أدمن (سرّي)
- `SuperAdmin__DisplayName` = الاسم الظاهر (اختياري)
- `Push__PublicKey` / `Push__PrivateKey` / `Push__Subject` = مفاتيح VAPID لخدمة Web Push (سرّي)
- `AllowedHosts=<subdomain>.runasp.net` (أو الدومين المعتمد)

متغيرات اختيارية:

- `Security__RateLimits__register__PermitLimit` و`WindowSeconds` (الافتراضي ٣٠/ساعة)
- `Security__RateLimits__login__PermitLimit` و`WindowSeconds` (الافتراضي ١٢٠/٥ دقائق)
- `Security__CspReportOnly=true` (للتشخيص الطارئ فقط)

---

## ٤. إعدادات HTTPS والـCache

- فعّل شهادة HTTPS على الاستضافة (`runasp.net` عبر تذكرة الدعم على الخطة المجانية) حتى تعمل كوكيز `__Host-rf_auth` والـService Worker وWeb Push.
- تأكد من عدم تخزين `/api/*` أو `ngsw.json` أو `ngsw-worker.js` أو `index.html` في أي كاش وسيط عند التحديث.
- للتفاصيل الكاملة عن النشر على الخطة المجانية لـ MonsterASP.NET، راجع [`docs/DEPLOY-MONSTERASP.md`](DEPLOY-MONSTERASP.md).
