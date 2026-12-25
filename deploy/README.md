# تشغيل Power Fitness على سيرفر واحد (Docker)

السيرفر واحد وعليه كل حاجة: قاعدة البيانات SQL Server Express، والـ API (ASP.NET Core 10)، والموقع (Next.js 16)، وCaddy اللي بيعمل HTTPS لوحده.

```
الإنترنت ──443──> Caddy ──/api /uploads /hubs /health──> api:8080 ──> db:1433
                        └──────────── باقي الصفحات ─────> web:3000
```

البورتات المفتوحة للإنترنت هي 22 و80 و443 بس. قاعدة البيانات والـ API مش ظاهرين برّه السيرفر.

| الملف | وظيفته |
|---|---|
| `docker-compose.yml` | الخدمات الأربعة والـ volumes |
| `Caddyfile` | الشهادة (HTTPS) وتوزيع المسارات |
| `.env.example` | الإعدادات. بيتنسخ لـ `.env` على السيرفر، و`.env` عمره ما يترفع على GitHub |
| `api.Dockerfile` / `web.Dockerfile` | بناء الـ API والموقع |
| `server-setup.sh` | تجهيز السيرفر أول مرة |
| `deploy.sh` | أول تشغيل وكل تحديث |
| `backup.sh` / `restore.sh` | النسخ الاحتياطي والاسترجاع |
| `sql/` | إنشاء قاعدة البيانات ويوزر مخصوص للـ API (الـ API ما بيستخدمش `sa`) |

---

## 1) أول تشغيل

**المطلوب قبل ما تبدأ:**
- سيرفر Ubuntu 24.04 فيه 4 GB رام على الأقل (8 GB أريح).
- مفتاح SSH متضاف للسيرفر.
- الدومين متوجّه للسيرفر: سجل `A` بالـ IP. لو الـ DNS على Cloudflare خليه **DNS only** (السحابة الرمادي).

```bash
ssh root@SERVER_IP
git clone https://github.com/Fady519/<repo>.git /opt/gym
cd /opt/gym
git checkout fullstack
sudo bash deploy/server-setup.sh      # مرة واحدة بس
cd deploy
./deploy.sh                           # أول مرة بيعمل .env ويقف
nano .env                             # SITE_DOMAIN و GYM_NAME و SUPERADMIN_EMAIL (والإيميل لو جاهز)
./deploy.sh                           # بيبني ويشغّل
```

**اللي بيحصل في التشغيل التاني:**
- بيولّد كل الباسوردات والمفاتيح عشوائي جوه `.env`: الـ SQL و JWT ومفتاح النسخ الاحتياطي.
- الـ API بيعمل قاعدة البيانات والجداول، وبيعمل حساب صاحب الجيم (SuperAdmin).
- باسورد صاحب الجيم بيتطبع **مرة واحدة بس** على الشاشة، وبعدها بيتمسح من `.env`.
  - اكتبه في مدير الباسوردات وسلّمه لصاحب الجيم وجهاً لوجه.
  - بعد أول دخول لازم يغيّره.
- بعد كده بيتأكد إن `https://الدومين/health` شغال.

**احفظ برّه السيرفر** (في مدير الباسوردات): ملف `.env` كله، أو على الأقل `BACKUP_PASSPHRASE`. من غيره النسخ الاحتياطية ما تتفتحش.

**الإيميل (Resend):**
1. اعمل API key.
2. حطه في `SMTP_PASSWORD`.
3. خلّي `SMTP_ENABLED=true` و `SMTP_FROM_EMAIL=no-reply@الدومين`.
4. شغّل `./deploy.sh` تاني.

---

## 2) التحديث

```bash
cd /opt/gym/deploy && ./deploy.sh
```

**السكريبت بيعمل الآتي بالترتيب:**
1. `git pull`.
2. نسخة احتياطية قبل أي تغيير.
3. يبني.
4. يشغّل.
5. يستنى لحد ما الـ API والموقع يبقوا healthy.

تحديثات قاعدة البيانات (migrations) بتتطبق لوحدها أول ما الـ API يقوم.

**لو التحديث بوّظ حاجة:** `./deploy.sh --rollback` بيرجّع النسخة اللي قبلها.
- لو التحديث غيّر في قاعدة البيانات، استرجع كمان النسخة الاحتياطية اللي اتعملت قبله (القسم 3).

**قبل أي تحديث فيه migration على بيانات حقيقية:** جرّبه الأول على نسخة staging أو على جهازك (القسم 5).

---

## 3) النسخ الاحتياطي والاسترجاع

- **كل يوم الساعة 3:30 الفجر (بتوقيت القاهرة)** بيتعمل أرشيف واحد مشفّر في `backups/archives`، وجواه:
  - قاعدة البيانات.
  - الصور وإيصالات الدفع.
  - مفاتيح Data Protection.
  - ملف `.env`.
- **النسخة المحلية** بتتشال بعد 14 يوم.
- **النسخة البعيدة:** لو `RCLONE_REMOTE` متظبط، الأرشيف بيتنسخ برّه السيرفر، ويفضل هناك 90 يوم.
- **سجل النسخ:** `/var/log/gym-backup.log`.

**ظبط النسخة البعيدة مرة واحدة:**
1. شغّل `rclone config` واعمل remote اسمه `gdrive` (Google Drive أو أي object storage).
2. اكتب في `.env`: `RCLONE_REMOTE=gdrive:PowerFitness-backups`.
3. شغّل `./backup.sh` مرة بإيدك واتأكد إن الملف وصل.

**تنبيه لما النسخ يقف:** حط رابط من healthchecks.io في `BACKUP_PING_URL`. لو النسخة ما اتعملتش، الموقع هيبعتلك إيميل.

**الاسترجاع:**
```bash
ls backups/archives
./restore.sh backups/archives/powerfitness-20270115-033000.tar.gpg
```
- قبل ما يبدأ بيطلب منك تكتب `RESTORE`.
- قبل ما يستبدل أي حاجة بياخد نسخة من الوضع الحالي.

**على سيرفر جديد خالص** (السيرفر القديم وقع):
1. `server-setup.sh`.
2. نزّل الأرشيف من الـ remote في `deploy/backups/archives`.
3. `./restore.sh <الأرشيف>`. هيسألك على الـ passphrase، ويرجّع `.env` وكل حاجة.
4. غيّر سجل الـ DNS للـ IP الجديد.

**جرّب الاسترجاع مرة كل شهر أو اتنين** على جهازك أو على سيرفر تجريبي. النسخة اللي عمرك ما جربت ترجعها مش مضمونة.

---

## 4) أوامر بتحتاجها

```bash
cd /opt/gym/deploy
docker compose ps                         # حالة الخدمات
docker compose logs -f --tail 100 api     # لوج الـ API
docker compose logs --tail 100 web caddy
docker compose restart api
df -h && docker system df                 # المساحة
```

| المشكلة | تعمل إيه |
|---|---|
| الشهادة ما طلعتش | الدومين لازم يشاور على الـ IP، والبورت 80 لازم يكون مفتوح. Cloudflare لازم يكون DNS only. بعدها شوف `docker compose logs caddy`. |
| الـ API مش healthy | شوف `docker compose logs api`. غالباً السبب في `.env` أو في migration. |
| قاعدة البيانات ما بتقومش | الرام قليلة. قلّل `SQL_MEMORY_LIMIT_MB` (مثلاً 1536 على سيرفر 4 GB). |
| الإيميلات مش بتوصل | `SMTP_ENABLED=true` والـ API key صح؟ والدومين متأكد (verified) في Resend؟ |
| المساحة خلصت | `docker image prune -a` وشوف `backups/archives`. |

---

## 5) تجربة على جهازك (Windows + Docker Desktop)

```powershell
cd deploy
copy .env.example .env
# في .env:  SITE_DOMAIN=localhost:8443   و HTTP_PORT=8880   و HTTPS_PORT=8443   و SUPERADMIN_EMAIL=you@example.com
docker compose --env-file .env up -d --build
```

- **الباسوردات:** املا `SQL_SA_PASSWORD` و`DB_APP_PASSWORD` و`JWT_KEY` و`SUPERADMIN_PASSWORD` بإيدك في `.env` (حروف إنجليزي كبيرة وصغيرة وأرقام بس، من غير رموز، و`JWT_KEY` أطول من 32 حرف)، لأن `deploy.sh` سكريبت bash. أو شغّله من WSL.
- **البورتات:** على الجهاز بنستخدم 8880 و8443 بدل 80 و443، لأن البورت 80 غالباً بيكون مشغول على ويندوز (IIS مثلاً).
- **فتح الموقع:** افتح `https://localhost:8443`. المتصفح هيحذّرك من الشهادة لأن Caddy بيعمل شهادة محلية للتجربة، وده طبيعي.
- **وقف التجربة:** `docker compose down`. لو عايز تمسح البيانات كمان: `docker compose down -v`.

---

## 6) أكتر من جيم على نفس السيرفر

- لكل جيم فولدر لوحده وفيه نسخة من الريبو.
- لكل فولدر `.env` بـ `COMPOSE_PROJECT_NAME` مختلف ودومين مختلف.
- بس Caddy واحد بس هو اللي يقدر يمسك 80/443. فلما تضيف الجيم التاني لازم تنقل Caddy لملف compose مشترك.
- اعمل الخطوة دي لما يبقى عندك عميل تاني فعلاً.
