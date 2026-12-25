# IranSMS

[![NuGet](https://img.shields.io/nuget/vpre/IranSMS.svg)](https://www.nuget.org/packages/IranSMS)
[![NuGet](https://img.shields.io/nuget/vpre/IranSMS.Extensions.DependencyInjection.svg)](https://www.nuget.org/packages/IranSMS.Extensions.DependencyInjection)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)

IranSMS یک کتابخانه .NET غیر وابسته به سرویس‌دهنده‌های پیامکی است که با پشتیبانی از APIهای غیرهمزمان، امکان کار با درگاه‌های مختلف پیامک ایرانی را فراهم می‌کند.

## پکیج ها


```bash
dotnet add package IranSMS --version 1.0.0
dotnet add package IranSMS.Extensions.DependencyInjection 1.0.0
```

پکیج اول شامل Core، قراردادها و Providerها است. پکیج دوم ثبت Providerهای نام گذاری شده با `IHttpClientFactory` را برای .NET 8 و .NET 10 اضافه می کند.

## Target Frameworkها

پکیج Core:

- `net462`
- `netstandard2.0`
- `net8.0`
- `net10.0`

پکیج DI:

- `net8.0`
- `net10.0`

خروجی `netstandard2.0` مسیر سازگاری برای تعداد زیادی از پروژه های قدیمی و جدید است. خروجی های اختصاصی برای جاهایی نگه داشته شده اند که رفتار شبکه یا سازگاری Runtime تفاوت واقعی دارد.

## درگاه های موجود

- Kavenegar
- SMS.ir
- IPPanel
- MeliPayamak
- Ghasedak
- Faraz SMS
- Bale؛ پیام رسان است و SMS اپراتوری نیست

درگاه های قدیمی SOAP تا زمان بررسی مستقل Endpoint، TLS و ساختار پاسخ، Supported اعلام نمی شوند.

## وضعیت ارسال

`SmsSendResult.IsSuccess` یعنی درگاه درخواست همه گیرنده ها را پذیرفته است. این مقدار به معنی تحویل قطعی پیام به گوشی نیست.

مدل خطا شامل این اطلاعات است:

- کد Provider
- HTTP Status
- موقتی بودن خطا
- مرحله وقوع خطا با `FailureStage`
- احتمال پذیرفته شدن درخواست با `RequestMayHaveBeenAccepted`
- ایمنی Retry با `RetrySafety`
- `Retry-After`
- Request ID درگاه

پکیج Retry خودکار انجام نمی دهد؛ چون ممکن است درگاه پیام را پذیرفته باشد ولی پاسخ در شبکه از بین رفته باشد. خطاهای شبکه، Timeout، پاسخ خراب و HTTP 5xx به صورت محافظه کارانه ارزیابی می شوند و Retry کور در وضعیت مبهم مجاز اعلام نمی شود.

## ایمنی شبکه و حافظه

- تمام عملیات Providerها Async هستند.
- `CancellationToken` تا لایه HTTP منتقل می شود.
- Timeout داخلی از Cancellation کاربر جدا است.
- برای هر درخواست `HttpClient` جدید ساخته نمی شود.
- Response با `ResponseHeadersRead` و سقف حجمی خوانده می شود.
- JSON و Form با سقف بایت نهایی ساخته می شوند.
- تعداد درخواست همزمان هر Provider محدود است.
- HTTPS به صورت پیش فرض اجباری است.
- Redirect و Cookie در Handler داخلی غیرفعال هستند.
- Options هنگام ساخت Provider Snapshot می شوند.
- متن خطا و داده های تشخیصی قبل از نگهداری محدود می شوند.
- شماره، متن پیام، API Key و URL کامل وارد Telemetry داخلی نمی شوند.
- لاگرهای پیش فرض درخواست در `IHttpClientFactory` حذف شده اند. این کار Activity داخلی `System.Net.Http` یا ابزارهای سفارشی میزبان را غیرفعال نمی کند؛ میزبان باید URL کامل درخواست های Kavenegar را قبل از Export حذف یا Redact کند.


## استفاده با DI

```csharp
services.AddIranSMS(builder => builder
    .AddSmsIr("primary", options =>
    {
        options.ApiKey = configuration["Sms:SmsIr:ApiKey"]!;
        options.LineNumber = configuration["Sms:SmsIr:LineNumber"]!;
    })
    .AddKavenegar("fallback", options =>
    {
        options.ApiKey = configuration["Sms:Kavenegar:ApiKey"]!;
        options.SenderNumber = configuration["Sms:Kavenegar:Sender"]!;
    }));

ISmsProviderResolver resolver = serviceProvider.GetRequiredService<ISmsProviderResolver>();
SmsClient client = resolver.CreateClient("primary");
```

## کنترل های انتشار

CI این موارد را بررسی می کند:

- Analyzerهای پیشنهادی .NET با تبدیل Warning به Error
- قرارداد API سطح سورس و Package Validation روی اسمبلی نهایی
- پین بودن همه GitHub Actionها به Commit SHA کامل
- وجود Package lock برای نسخه Stable
- Build روی Windows و Linux
- Test روی .NET 8 و .NET 10
- اجرای واقعی Smoke Test روی .NET Framework 4.6.2 در Windows
- تست پاسخ های Sanitized تمام Providerها
- Package Validation و NuGet Audit
- نصب پکیج ساخته شده از Local Feed
- بررسی محتوای nupkg
- بررسی API Contract
- بررسی الگوهای خطرناک Async و Secret
- Live Test دستی با حساب واقعی
- Load و Memory Smoke Test زمان بندی شده

انتشار NuGet با Trusted Publishing و GitHub OIDC انجام می شود و API Key دائمی NuGet داخل Secret نگهداری نمی شود. Actionهای Workflow به SHA کامل پین شده اند و اسمبلی های رسمی شاخه `1.x` برای ثابت ماندن Assembly Identity بدون Strong Name منتشر می شوند.

## ساخت

نسخه SDK در `global.json` پین شده است. اگر SDK روی سیستم نصب نباشد، اسکریپت Build آن را از طریق اسکریپت رسمی Microsoft داخل پوشه محلی `.dotnet` نصب می کند.

```bash
./pack-client.sh
```

یا:

```bash
./Build-NuGet.cmd
```

## مجوز

این پروژه با استفاده از مجوز Apache License نسخه ۲.۰ ارائه شده است. دیدن لایسنس `LICENSE`.
