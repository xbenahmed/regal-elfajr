# رجال الفجر — دليل النشر والأمان

> الدليل ده ليك إنت يا محمد، مش محتاج تبقى sysadmin. اتبع الخطوات بالترتيب، ولو خطوة مش واضحة قف عندها واسألني قبل ما تكمّل.
> الإعدادات دي بتحمي الموقع من الهجوم من برا (Cloudflare) ومن الهجوم اللي بيعدّي من غيره (التطبيق نفسه). لو Cloudflare اتعدّت، التطبيق لسه بيحمي نفسه.
> أي رقم أو اسم في لوحة Cloudflare ممكن يتغيّر، فلو لقيت حاجة مختلفة عن اللي هنا اتبع اللي في اللوحة وسيب الملاحظة دي.

---

## §0 — الصورة الكبيرة

الزائر بيكلّم الموقع كده:

1. **الزائر** بيفتح الدومين من الموبايل أو الكمبيوتر.
2. **Cloudflare** بيستقبل الطلب الأول: بيشغّل الـ HTTPS، وبيفحص الطلب بالـ WAF، وبيحدّ عدد الطلبات، وبيخزّن الملفات الثابتة.
3. **الـorigin** (الجهاز اللي عليه IIS عندك) بيستقبل بس الطلبات اللي جاية من Cloudflare.
4. **التطبيق** (ASP.NET Core) بيطبّق حدوده الخاصة: حد لحجم الطلب، قفل الحساب بعد محاولات غلط، هيدرز أمان، ورسايل خطأ من غير تفاصيل.

النتيجة: حتى لو حد عدّى Cloudflare، التطبيق نفسه مش هيسيب نفسه مفتوح.

---

## §1 — الـDNS

1. ادخل على Cloudflare، واختار الدومين، وروح لقسم **DNS**.
2. لو الدومين لسه عند مزوّد تاني، غيّر الـnameservers عنده للاتنين اللي Cloudflare بيدّيهم لك (اتأكد من الخطوات في لوحة Cloudflare). استنى لحد ما الدومين يظهر Active.
3. اعمل سجلات **A** و **AAAA** للدومين نفسه (apex) ولـ `www`، وكلهم يشاوروا على IP الجهاز بتاعك.
4. في عمود **Proxy status** لازم كل سجل يكون **Proxied** (السحابة البرتقالي). ممنوع أي سجل رمادي (DNS only) يشاور على IP الجهاز، لأن ده بيكشف الـIP للناس.
5. لو في سجلات تانية زي `mail` أو `ftp` أو أي subdomain بيشاور على نفس IP الجهاز ومتسجّلش رمادي، اعملها رمادي بعيد عن الجهاز، أو غيّر الـIP، أو اتأكد إنها مش على نفس الجهاز.
6. لو الـIP ده كان ظاهر للناس قبل كده (مثلًا في سجل قديم أو في رسالة)، فكّر تغيّر الـIP بتاع الجهاز أو الـISP.

---

## §2 — الـSSL/TLS

1. روح لـ **SSL/TLS → Overview** واختار **Full (strict)**. ممنوع تختار **Flexible**، لأنه بيعمل loop في الـHTTPS redirect، وكمان الوصلة من Cloudflare للجهاز بتبقى HTTP عادي.
2. روح لـ **SSL/TLS → Origin Server** واعمل **Create Certificate**:
   - Key type: **RSA**.
   - Hostnames: الدومين نفسه (apex) + `www`.
   - Certificate Validity: **15 years**.
3. Cloudflare هيدّيك **Origin Certificate** و**Private Key**. احفظهم فورًا في مكان آمن، لأن الـPrivate Key مش هيظهر تاني.
4. حوّل الشهادة والـKey لملف **PFX** (اتأكد من الخطوات في لوحة Cloudflare أو في أداة OpenSSL، وحط كلمة سر قوية للملف).
5. على الجهاز، ثبّت ملف الـPFX في **Local Machine → Personal** (من `certlm.msc`).
6. في **IIS Manager**، روح للـsite بتاعك واختار **Bindings**، واعمل binding على **443** بنوع **https**، واختار الشهادة اللي ثبتّها، واختار **Require Server Name Indication (SNI)** وحط الدومين فيه.
7. روح لـ **SSL/TLS → Edge Certificates** وفعّل:
   - **Always Use HTTPS** = On.
   - **Minimum TLS Version** = **TLS 1.2**.
   - **TLS 1.3** = On.
8. **ما تفعّلش HSTS preload** دلوقتي. الـHSTS نفسه هيتضبط من التطبيق (مدة سنة، من غير subdomains). لما نختار الدومين النهائي نراجع الموضوع.

---

## §3 — الـWAF

1. روح لـ **Security → WAF** (أو **Security → Overview** حسب الواجهة الحالية، اتأكد من الاسم في لوحة Cloudflare).
2. فعّل **Managed rules** (الـCloudflare Managed Ruleset). ده بيحمي من الهجمات المعروفة.
3. اعمل **Custom rule** جديدة بالشرط ده:
   - الشرط: الـPath يبدأ بـ `/api/` **و** الـMethod مش واحد من (`GET`, `POST`, `PUT`, `DELETE`).
   - الإجراء: **Block**.
   - الغرض: أي method غريب على `/api` يتقفل من البداية.
4. **ما تعملش** Country blocks (حظر دول). ده بيضرب الناس اللي مسافرين أو بيستخدموا VPN من غير ما يفيد كتير.

---

## §4 — قاعدة الـRate limit

1. روح لـ **Security → WAF → Rate limiting rules** واعمل **Create rule**.
2. الشرط: `starts_with(http.request.uri.path, "/api/auth/")`.
3. الـCharacteristics: per **IP**.
4. الحدود (اتأكد من الأرقام في لوحة Cloudflare، لأنها بتختلف حسب الخطة):
   - **Free plan**: 5 طلبات كل 10 ثواني، والحظر 10 ثواني. «(اتأكد من الرقم في لوحة Cloudflare)»
   - **Paid plan**: 20 طلب كل دقيقة، والحظر 10 دقايق. «(اتأكد من الرقم في لوحة Cloudflare)»
5. التطبيق نفسه كمان بيحدّ الطلبات (جدول الـDecision 6 في الخطة). الاتنين بيشتغلوا مع بعض.

---

## §5 — Bot Fight Mode

1. روح لـ **Security → Bots** وفعّل **Bot Fight Mode**.
2. **لو** الـAPI بدأ ياخد 403 أو challenge (تحدّي)، أو لو uptime monitor بتاعك اتقفل، **اطفي** Bot Fight Mode الأول، وبعدين راجع الـWAF rules.

---

## §6 — «I'm Under Attack»

1. الزرار ده للطوارئ بس، لما يكون في هجوم فعلي وواضح.
2. الـPWA شغال من غير نت، بس **الـsync وتسجيل الإشعارات (push) هيفشلوا** وإحنا شغّالين بالزرار ده.
3. قبل ما تفعّله، جرّب الأول قاعدة **Managed Challenge** على المسارات اللي مش `/api/*` بس.
4. بعد ما الهجوم يخلص، **اطفي** الزرار وراجع الـSecurity → Events.

---

## §7 — الـCache

1. روح لـ **Caching → Cache Rules** واعمل القواعد دي.
2. **Bypass cache** (ما تخزّنش) للمسارات دي:
   - `/api/*`
   - `/`
   - `index.html`
   - `ngsw.json`
   - `ngsw-worker.js`
   - `safety-worker.js`
   - `worker-basic.min.js`
   - `manifest.webmanifest`
   - `theme-init.js`

   السبب: Cloudflare بيخزّن ملفات `.js` by default، ولو الـService Worker اتخزن غلط هيتجمّد التحديث عند الناس.
3. **Cache** الملفات الثابتة دي بـEdge TTL شهر:
   - `*.js` و `*.css` اللي فيها hash في الاسم.
   - `/media/*`
   - `/icons/*`
4. روح لـ **Speed → Optimization** (أو **Content**، اتأكد من المكان في لوحة Cloudflare) و**اطفي** الحاجات دي. دي كلها بتحقن scripts inline، والـCSP في التطبيق بيمنعها:
   - **Rocket Loader** = OFF.
   - **Email Obfuscation** = OFF.
   - **Web Analytics** auto-inject / **Zaraz** = OFF.
   - **Mirage** = OFF.

   **تحذير:** لو فعّلت أي واحدة منهم، الصفحة هتفتح بس الـconsole هيملا بأخطاء CSP، وممكن الـapp يتكسر في حاجات زي الـtheme والـSW.

---

## §8 — قفل الـorigin (اختار واحدة)

الهدف: الجهاز ميقبلش غير الطلبات اللي جاية من Cloudflare. اختار طريقة من (A) أو (B) أو (C).

### (A) Windows Firewall

1. افتح PowerShell **كـAdministrator** وشغّل الكود ده بالظبط:

```powershell
$v4 = (Invoke-RestMethod 'https://www.cloudflare.com/ips-v4').Trim() -split "`n"
$v6 = (Invoke-RestMethod 'https://www.cloudflare.com/ips-v6').Trim() -split "`n"
New-NetFirewallRule -DisplayName 'HTTPS from Cloudflare only' -Direction Inbound -Protocol TCP -LocalPort 443 -RemoteAddress ($v4 + $v6) -Action Allow
```

2. افتح **wf.msc** واتأكد إن مفيش قاعدة Inbound بتفتح 80 أو 443 لـ **Any**. لو فيه، عطّلها أو امسحها.
3. اقفل RDP (منفذ 3389) وخليه يقبل IP بتاعك بس.
4. الـIP ranges دي بتتغيّر، فكرر الأمر ده كل 3 شهور (انظر §9).

### (B) IIS «IP Address and Domain Restrictions»

1. ثبّت الـfeature **IP Address and Domain Restrictions** من Windows Features لو مش موجودة.
2. في IIS Manager، روح للـsite واختار **IP Address and Domain Restrictions**.
3. اختار **Deny unlisted clients** من الـEdit Feature Settings.
4. ضيف **Allow entry** لكل الـIP ranges بتاعة Cloudflare (IPv4 و IPv6) من `cloudflare.com/ips`.

### (C) Cloudflare Tunnel (الأنسب لو الاستضافة بتسمح بخدمة)

1. مفيش أي منفذ inbound بيتفتح على الجهاز. الـTunnel بيتصل بـCloudflare من برا.
2. في إعداد الـTunnel، اعمل public hostname للدومين، واختار الـservice على **HTTPS** على `localhost` (الـbinding اللي على 443).
3. لازم تفعّل **noTLSVerify: true** (عشان الشهادة على الـlocalhost مش هتتطابق مع اسم الدومين، ومن غيرها هيحصل redirect loop).
4. في متغيرات البيئة للتطبيق (§9)، ضيف:
   - `Security__TrustedProxies__0=127.0.0.1`
   - `Security__TrustedProxies__1=::1`

   ده بيخلي التطبيق يثق في `CF-Connecting-IP` بس لما الطلب جاي من الـTunnel نفسه على الجهاز.

---

## §9 — متغيرات البيئة (Environment variables)

الأسرار (الـconnection string وكلمة سر الـsuper admin) **ماتتحطش** في `appsettings*.json` ولا في git. حطها في متغيرات البيئة على الجهاز أو في `dotnet user-secrets` (اتأكد من الطريقة مع المطوّر).

ضيف المتغيرات دي على مستوى الجهاز أو الـApp Pool:

- `ASPNETCORE_ENVIRONMENT=Production`
- `ConnectionStrings__Default` = الـconnection string (سرّي)
- `Push__*` = إعدادات الـWeb Push وVAPID (سرّي)
- `AllowedHosts=<domain>;www.<domain>` (حط الدومين بتاعك)
- كلمة سر الـsuper admin (سرّي — عبر متغيرات البيئة أو `dotnet user-secrets` فقط)

متغيرات اختيارية:

- `Security__RateLimits__login__PermitLimit` (لضبط حد تسجيل الدخول، الافتراضي 20 كل 5 دقايق)
- `Security__CspReportOnly=true` (للطوارئ بس: بيخلّي الـCSP يسجّل المخالفات من غير ما يمنعها)

**كل 3 شهور وقبل كل deploy:** قارن `Security:CloudflareRanges` في `appsettings.json` مع `cloudflare.com/ips`. ولو اتغيّر حاجة، حدّث التطبيق وقائمة الـFirewall مع بعض في نفس الوقت.

---

## §10 — IIS

1. ثبّت **.NET 10 Hosting Bundle** على الجهاز (اتأكد من رقم النسخة في الموقع الرسمي لـMicrosoft). ومن بعدها اعمل restart لـIIS.
2. **Application Pool** للموقع:
   - **.NET CLR version**: No Managed Code.
   - **Start Mode**: **AlwaysRunning**.
   - **Idle Time-out (minutes)**: **0**.
   - **Regular Time Interval (minutes)**: **0** (أو recycle واحد بعيد عن وقت الفجر).
   - **Disable Overlapped Recycle**: **True**. لو مش مفعّلة، التذكيرات هتتبعت مرتين.
   - **Maximum Worker Processes**: **1**.
3. للـsite نفسه، فعّل **Preload Enabled** (من Application Initialization). ده عشان الـBackgroundService بتاع الإشعارات يشتغل من أول ما الـsite يتفتح.
4. ضيف الـweb.config ده في جذر الـsite (أو عدّل الموجود بنفس الشكل):

```xml
<system.webServer>
  <security><requestFiltering removeServerHeader="true">
    <requestLimits maxAllowedContentLength="1048576" maxUrl="4096" maxQueryString="2048" />
  </requestFiltering></security>
  <httpProtocol><customHeaders><remove name="X-Powered-By" /></customHeaders></httpProtocol>
</system.webServer>
```

---

## §11 — بعد كل deploy (Checklist)

اعمل الخطوات دي بعد كل نشر:

1. شغّل `curl -I https://<domain>` وتأكد إن الـheaders موجودة، وخصوصًا `Strict-Transport-Security`. وبعدين افتح securityheaders.com وادخل الدومين وشوف النتيجة.
2. جرّب تفتح الـIP المباشر للجهاز من برا الشبكة. لازم يترفض (لو الـfirewall أو الـTunnel شغّالين صح).
3. اعمل 25 تسجيل دخول غلط بسرعة. المفروض تلاقي **429** مع `Retry-After` بعد الحد.
4. افتح لوج الموقع وتأكد إن الـIP اللي بيظهر هو IP الزائر الحقيقي، مش IP الـCloudflare.
5. افتح الموقع في Chrome وافتح الـConsole: مفيش أخطاء CSP.
6. تأكد إن التطبيق بيتحدّث (الـService Worker بيجيب النسخة الجديدة).

---

## §12 — لو في هجوم (Runbook)

1. افتح **Security → Events** في Cloudflare وشوف إيه اللي بيتعمل ومن فين.
2. ضيف قاعدة أو شدّد قاعدة موجودة (مثلًا الـrate limit على `/api/auth/` أو قاعدة WAF على الـIP أو الـcountry).
3. **آخر حل بس:** فعّل «I'm Under Attack» (§6). الناس هيفضلوا يستخدموا التطبيق offline، بس الـsync والإشعارات هتقف لحد ما تطفيه.
4. لما الهجوم يخلص، **اطفي** «I'm Under Attack» وراجع الـEvents والقواعد اللي ضفتها، وشيل اللي مش محتاجه.

---

## نقاط تحتاج مراجعة قبل النشر

النقاط التالية تتطلب قرارًا قبل الإطلاق الفعلي:

1. **أرقام الـRate limit:** خصوصًا `register` (20 كل 15 دقيقة). لو هنعمل إطلاق في مسجد والناس كلها على Wi-Fi واحد، ممكن الرقم ده يقفل ناس بجد.
2. **الدومين:** لما تختاره، نحط `AllowedHosts`، ونراجع HSTS (subdomains وpreload).
3. **قفل الـorigin:** تختار Windows Firewall ولا IIS restrictions ولا Cloudflare Tunnel (§8).
4. **خطة Cloudflare:** الـFree فيها rate limit period 10 ثواني بس، ولو هتحتاج أكتر لازم تشوف خطة مدفوعة (§4).
