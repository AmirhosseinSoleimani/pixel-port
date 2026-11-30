# استقرار سریع PixelPort بدون Docker

این بسته از سورس واقعی PixelPort (.NET 8 / PostgreSQL / EF Core) آماده شده است.

## یک دستور روی Windows PowerShell

پروژه را در یک مسیر محلی Extract کنید و در ریشه پروژه اجرا کنید:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\deploy.ps1
```

پیش‌نیاز روی ویندوز: `dotnet` SDK 8 یا جدیدتر، `ssh`، `scp` و `tar` در PATH. روی سرور Ubuntu 22.04: **Nginx فعال، PostgreSQL Native فعال روی 127.0.0.1:5432، دسترسی sudo کاربر bpjadmin**. به `dotnet-ef`، نصب .NET Runtime روی Ubuntu، Docker یا Build جداگانه فرانت‌اند نیازی نیست. اگر PostgreSQL روی سرور نصب/فعال نباشد، اسکریپت صریحاً متوقف می‌شود و چیزی را حدس نمی‌زند.

اسکریپت `dotnet publish` برای linux-x64 با `--self-contained true` می‌گیرد، خروجی را از طریق SCP منتقل می‌کند، پایگاه داده مجزای `pixelport_store` و نقش `pixelport_app` را فقط در اولین اجرا ایجاد می‌کند، و برنامه را با `systemd` به صورت `pixelport.service` روی `127.0.0.1:5010` بالا می‌آورد. **Migration موجود `20261112000000_InitialCreate` به شکل خودکار با `MigrateAsync` در شروع برنامه اجرا می‌شود**؛ ابزار EF CLI لازم نیست. فروشگاه و API در یک هاست هستند؛ `wwwroot` همراه خروجی منتشر می‌شود.

Nginx روی همان پورت عمومی 8083 باقی می‌ماند و به PixelPort روی 5010 وصل می‌شود. در صورت فعال بودن لینک `/etc/nginx/sites-enabled/unified-user-system`، این لینک از دسترس 8083 خارج می‌شود اما فایل تنظیمات آن در `sites-available` و سرویس قدیمی که روی 5000 کار می‌کند حذف یا متوقف نمی‌شوند. **یعنی 8083 از برنامه سابق به PixelPort اختصاص داده می‌شود.**

Swagger به صورت عمومی و بدون شرط Development یا احراز هویت Swagger ارائه می‌شود:

http://46.209.222.131:8083/swagger/index.html

فروشگاه: http://46.209.222.131:8083/

دستور بررسی پس از استقرار:

```bash
sudo systemctl status pixelport --no-pager
sudo journalctl -u pixelport -n 70 --no-pager
curl -f http://127.0.0.1:5010/api/health
curl -I http://127.0.0.1:8083/swagger/index.html
```

## نکته حیاتی درباره ورود و امنیت

سورس اولیه **کد OTP ثابت `00000`** و درگاه پرداخت شبیه‌سازی‌شده دارد. چنین کدی اگر برای اینترنت باز باشد، هرکس می‌تواند با شماره مدیر آزمایشی وارد شود. برای اینکه **Swagger در یک محیط Production فعال شود بدون اینکه سیستم ورود ناامن به صورت خودکار در اینترنت باز شود**، گارد شروع برنامه برداشته و به Endpointهای OTP منتقل شده است: در سرور عمومی Endpointهای `POST /api/auth/otp/start` و `/api/auth/otp/verify` پیش‌فرض `503` برمی‌گردانند. Swagger و Endpointهای عمومی کاتالوگ کار می‌کنند. برای ورود و خرید واقعی باید یک Provider OTP و پرداخت امن توسعه یابند. دسترسی به Swagger به معنی حذف Authorization از APIهای خصوصی نیست.

**به درخواست کاربر اسکریپت Backup نمی‌گیرد و Docker نصب نمی‌کند.** اطلاعات آپلودشده در `/var/lib/pixelport/uploads` نگهداری می‌شوند تا با جایگزینی فایل‌های برنامه حذف نشوند. رمز دیتابیس در `/etc/pixelport/pixelport.env` با Permission محدود نگهداری می‌شود. نسخه‌های قبلی فایل‌های باینری نگهداری نمی‌شوند. در صورت توقف در میانه استقرار، خطا را از خروجی فرمان و `journalctl` بررسی کنید.

## محدودیت تأیید

در محیط تهیه این بسته `dotnet` و اتصال SSH به سرور در دسترس نبوده؛ بنابراین Build واقعی، اعمال Migration روی PostgreSQL واقعی، و تست آدرس عمومی **هنوز اجرا یا تأیید نشده‌اند**. Syntax اسکریپت Bash و کنترل‌های ایستای فایل‌ها بررسی شده‌اند. نتیجه نهایی را پس از اجرای PowerShell روی ویندوز می‌توان تأیید کرد.
