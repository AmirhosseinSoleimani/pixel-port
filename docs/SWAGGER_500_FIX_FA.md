# رفع HTTP 500 در Swagger پس از Deploy - PixelPort

### علت محتمل (با سورس تایید شده است)
بسته Swashbuckle.AspNetCore نسخه 6.6.2 از `[FromForm] IFormFile` در متد `AdminController.UploadImage` خطای تولید سند OpenAPI می‌دهد.
این خطا در زمان درخواست `/swagger/v1/swagger.json` رخ می‌دهد، نه هنگام Build.
خروجی Deploy شامل چند `Connection refused` اولیه و سپس `HTTP 500` است؛ چون اسکریپت پس از عبور از Health، Swagger را نیز بررسی می‌کند، احتمال خطای OpenAPI زیاد است. برای تایید قطعی خطای 500 باید Journal سرویس را دید.

### تغییرات
1. `src/PixelPort.Api/Controllers/StoreControllers.cs`: حذف `[FromForm]` فقط از `IFormFile file` و افزودن `[Consumes("multipart/form-data")]`. `[FromForm] bool isCover` باقی مانده است. احراز هویت و محدودیت حجم و نوع فایل تغییر نکرده‌اند.
2. `deploy/remote-deploy.sh`: نمایش واضح موفقیت یا شکست Swagger UI، سند Swagger و Frontend؛ هنگام خطا 80 خط آخر Journal سرویس چاپ می‌شود.

### نصب و انتشار روی ویندوز
فایل `PixelPort_Swagger500_Fix_ChangedOnly.zip` را در ریشه پروژه کنار `deploy.ps1` بگذارید و اجرا کنید:

```powershell
Expand-Archive -Path .\PixelPort_Swagger500_Fix_ChangedOnly.zip -DestinationPath . -Force
dotnet build .\PixelPort.sln -c Release
powershell -NoProfile -ExecutionPolicy Bypass -File .\deploy.ps1
```

### در صورت خطا
روی Ubuntu (بدون چاپ رمز عبور یا فایل env):

```bash
sudo systemctl status pixelport.service --no-pager -l
sudo journalctl -u pixelport.service -n 80 --no-pager
curl -i http://127.0.0.1:5010/api/health
curl -i http://127.0.0.1:5010/swagger/v1/swagger.json
```

### محدودیت تست
در محیط بسته‌سازی .NET SDK نصب نیست و Build واقعی اجرا نشده. صحت متن اصلاح، ساختار فایل‌ها و نحو Bash بررسی شده؛ اجرای نهایی فقط روی ویندوز/سرور شما تأیید می‌شود.
