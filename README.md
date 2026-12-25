# IranSMS

[![NuGet](https://img.shields.io/nuget/vpre/IranSMS.svg)](https://www.nuget.org/packages/IranSMS)
[![NuGet](https://img.shields.io/nuget/vpre/IranSMS.Extensions.DependencyInjection.svg)](https://www.nuget.org/packages/IranSMS.Extensions.DependencyInjection)
[![License](https://img.shields.io/badge/license-Apache--2.0-blue.svg)](LICENSE)

IranSMS is a provider-neutral, asynchronous .NET library for Iranian SMS gateways. 

## Packages

```bash
dotnet add package IranSMS --version 1.0.0
dotnet add package IranSMS.Extensions.DependencyInjection --version 1.0.0
```

`IranSMS` contains the core contracts and providers. The optional DI package adds named provider registration backed by `IHttpClientFactory` for .NET 8 and .NET 10 applications.

## Target frameworks

Core package:

- `net462`
- `netstandard2.0`
- `net8.0`
- `net10.0`

DI package:

- `net8.0`
- `net10.0`

The `netstandard2.0` asset is the compatibility path for many .NET Framework, .NET Core, Mono, Xamarin, and modern .NET applications. The explicit targets provide framework-specific networking behavior where it materially improves reliability.

## Included providers

- Kavenegar: normal SMS and lookup/pattern
- SMS.ir: bulk and verify
- IPPanel: normal SMS and pattern
- MeliPayamak: normal SMS and BaseServiceNumber pattern
- Ghasedak: bulk and NewOTP
- Faraz SMS: simple SMS and pattern/OTP
- Bale: phone-based messenger notification; not carrier SMS

## Direct usage

```csharp
using IranSMS;
using IranSMS.Models;
using IranSMS.Providers.SmsIr;

using var provider = new SmsIrSmsProvider(new SmsIrOptions
{
    ApiKey = configuration["Sms:ApiKey"]
        ?? throw new InvalidOperationException("Sms:ApiKey is required."),
    LineNumber = configuration["Sms:LineNumber"]
        ?? throw new InvalidOperationException("Sms:LineNumber is required.")
});

var client = new SmsClient(provider);
SmsSendResult result = await client.SendPatternAsync(
    new[] { "09120000000" },
    "123456",
    new[] { new SmsPatternParameter("Code", "481927") },
    cancellationToken);

if (result.SubmissionStatus == SmsSubmissionStatus.Rejected)
{
    SmsGatewayError? error = result.Error;
    logger.LogWarning(
        "SMS submission rejected. Provider={Provider}, Status={Status}, Stage={Stage}, MayBeAccepted={MayBeAccepted}, RetrySafety={RetrySafety}, RetryAfter={RetryAfter}",
        result.ProviderId,
        error?.HttpStatusCode,
        error?.FailureStage,
        error?.RequestMayHaveBeenAccepted,
        error?.RetrySafety,
        error?.RetryAfter);
}
```

`IsSuccess` means every recipient was accepted by the gateway. It does not prove handset delivery. Delivery receipts require a provider-specific status query or webhook integration.

## Dependency injection

```csharp
using Microsoft.Extensions.DependencyInjection;
using IranSMS.Extensions.DependencyInjection;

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

The DI package uses a bounded `SocketsHttpHandler`, disables redirects and cookies, rotates pooled connections, and removes the default `IHttpClientFactory` request loggers. Kavenegar places its API key in the URL path. This removal does not disable runtime `System.Net.Http` activities or custom HTTP instrumentation; hosts must filter or redact full outbound URLs before export.

## Networking and memory guarantees

- Fully asynchronous provider APIs with caller `CancellationToken` support.
- No `.Result`, `.Wait()`, `async void`, or per-request `HttpClient` construction.
- Separate `SmsRequestTimeoutException` for internal timeout; caller cancellation remains `OperationCanceledException`.
- `ResponseHeadersRead` plus a configurable hard response limit.
- Bounded JSON and URL-encoded request serialization based on final byte count.
- Per-provider concurrency gate.
- HTTPS required by default; plain HTTP must be enabled explicitly for a controlled legacy endpoint.
- Injected `HttpClient` ownership remains with the caller.
- Provider options are snapshotted when the provider is constructed.
- Bounded diagnostic messages, references, codes, recipients, and provider request IDs.
- No automatic send retry. Failures expose `FailureStage`, `RequestMayHaveBeenAccepted`, and `RetrySafety`; HTTP 5xx, transport loss, timeout, and unreadable responses are treated conservatively because blind retry can duplicate messages.

## Legacy pattern compatibility

```text
pattern:123456
Code:481927
Name:Pedram
```

```csharp
SmsSendResult result = await client.SendLegacyMessageAsync(
    new[] { "09120000000" },
    legacyMessage,
    cancellationToken);
```

## Build and release gates

```bash
./pack-client.sh
```

or on Windows:

```bash
./Build-NuGet.cmd
```

The build scripts use the SDK version pinned in `global.json`. When that SDK is not installed, the bootstrap scripts install it into the repository-local `.dotnet/` directory through the official `dotnet-install` script.

The pipeline performs:

- recommended .NET analyzers with warnings as errors
- source API contract verification and compiled package validation
- full-SHA GitHub Action pin verification
- preview-aware package-lock validation; lock files are mandatory for stable releases
- static secret and async-pattern checks
- builds on Windows and Linux
- tests on .NET 8 and .NET 10
- an executable .NET Framework 4.6.2 smoke test on Windows
- provider response fixture tests
- package validation and NuGet audit
- package-content validation
- installation and execution from a local NuGet feed
- separate manual live-provider contract tests
- scheduled load and managed-memory smoke tests

Publishing uses NuGet Trusted Publishing through GitHub OIDC. A permanent NuGet API key is not stored in the repository. Third-party workflow actions are pinned to reviewed full commit SHAs. Official `1.x` packages remain unsigned to preserve a stable assembly identity.

## License and attribution

This project is distributed under the Apache License 2.0. See `LICENSE`.
