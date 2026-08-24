using System.Net;
using System.Net.Http.Headers;
using IranSMS.Abstractions;
using IranSMS.Providers.Bale;
using IranSMS.Providers.Ghasedak;
using IranSMS.Providers.IpPanel;
using IranSMS.Providers.Kavenegar;
using IranSMS.Providers.MeliPayamak;
using IranSMS.Providers.SmsIr;
using IranSMS.Models;
using IranSMS.Providers.FarazSms;

namespace IranSMS.Tests;

public sealed class ProviderContractFixtureTests
{
    [Fact]
    public async Task SanitizedProviderFixtures_AreParsedAsAccepted()
    {
        await AssertAcceptedAsync(
            "Kavenegar/send-success.json",
            client => new KavenegarSmsProvider(
                new KavenegarOptions { ApiKey = "test-key", SenderNumber = "1000" }, client),
            "kavenegar",
            "123456789");
        await AssertAcceptedAsync(
            "SmsIr/send-success.json",
            client => new SmsIrSmsProvider(
                new SmsIrOptions { ApiKey = "test-key", LineNumber = "3000" }, client),
            "smsir",
            "pack-123");
        await AssertAcceptedAsync(
            "IpPanel/send-success.json",
            client => new IpPanelSmsProvider(
                new IpPanelOptions { ApiKey = "test-key", SenderNumber = "+983000" }, client),
            "ippanel",
            "ippanel-123");
        await AssertAcceptedAsync(
            "Ghasedak/send-success.json",
            client => new GhasedakSmsProvider(
                new GhasedakOptions { ApiKey = "test-key", SenderNumber = "3000" }, client),
            "ghasedak",
            "ghasedak-123");
        await AssertAcceptedAsync(
            "FarazSms/send-success.json",
            client => new FarazSmsProvider(
                new FarazSmsOptions { ApiKey = "test-key", SenderNumber = "3000", NumberFormat = FarazSmsNumberFormat.English }, client),
            "farazsms",
            "farazsms-123");
        await AssertAcceptedAsync(
            "MeliPayamak/send-success.json",
            client => new MeliPayamakSmsProvider(
                new MeliPayamakOptions
                {
                    Username = "test-user",
                    PasswordOrApiKey = "test-key",
                    SenderNumber = "3000"
                }, client),
            "melipayamak",
            "12345678901234567890");
        await AssertAcceptedAsync(
            "Bale/send-success.json",
            client => new BaleMessageProvider(
                new BaleOptions { ApiKey = "test-key", BotId = 1 }, client),
            "bale",
            null);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{malformed")]
    [InlineData("<html>secret-response-marker</html>")]
    public async Task UnexpectedNonJsonResponse_IsRejectedWithoutRetainingRawBody(string body)
    {
        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new SmsIrSmsProvider(
            new SmsIrOptions { ApiKey = "test-key", LineNumber = "3000" }, client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "fixture test"));

        Assert.False(result.IsSuccess);
        Assert.Equal(SmsSubmissionStatus.Rejected, result.SubmissionStatus);
        Assert.Equal("invalid_response", result.Error?.ProviderCode);
        Assert.Equal(SmsFailureStage.ParsingResponse, result.Error?.FailureStage);
        Assert.True(result.Error?.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsRetrySafety.Unsafe, result.Error?.RetrySafety);
        Assert.False(result.Error?.CanRetrySafely);
        Assert.False(result.CanRetrySafely);
        Assert.True(result.RequestMayHaveBeenAccepted);
        Assert.DoesNotContain("secret-response-marker", result.Error?.Message ?? string.Empty);
        Assert.Contains("non-JSON", result.Error?.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StructuredGatewayRejection_IsKnownNotAcceptedAndSafeFromDuplication()
    {
        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":0,\"message\":\"invalid template\"}")
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new SmsIrSmsProvider(
            new SmsIrOptions { ApiKey = "test-key", LineNumber = "3000" }, client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "fixture test"));

        Assert.False(result.IsSuccess);
        SmsGatewayError error = Assert.IsType<SmsGatewayError>(result.Error);
        Assert.False(error.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsRetrySafety.Safe, error.RetrySafety);
        Assert.True(error.CanRetrySafely);
        Assert.False(result.RequestMayHaveBeenAccepted);
        Assert.True(result.CanRetrySafely);
    }

    [Fact]
    public async Task ServerError_IsConservativelyMarkedAsPotentiallyAcceptedAndUnsafeToRetry()
    {
        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("{\"status\":0,\"message\":\"temporary provider failure\"}")
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new SmsIrSmsProvider(
            new SmsIrOptions { ApiKey = "test-key", LineNumber = "3000" }, client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "fixture test"));

        Assert.False(result.IsSuccess);
        SmsGatewayError error = Assert.IsType<SmsGatewayError>(result.Error);
        Assert.Equal(HttpStatusCode.InternalServerError, error.HttpStatusCode);
        Assert.True(error.IsTransient);
        Assert.True(error.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsRetrySafety.Unsafe, error.RetrySafety);
        Assert.False(error.CanRetrySafely);
        Assert.True(result.RequestMayHaveBeenAccepted);
        Assert.False(result.CanRetrySafely);
    }

    [Fact]
    public async Task RateLimitFixture_ExposesTransientMetadataWithoutRetrying()
    {
        int attempts = 0;
        string body = ReadFixture("SmsIr/rate-limited.json");
        using var client = new HttpClient(new DelegateHandler((_, _) =>
        {
            attempts++;
            var response = new HttpResponseMessage((HttpStatusCode)429)
            {
                Content = new StringContent(body)
            };
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(30));
            response.Headers.TryAddWithoutValidation("x-request-id", "rate-request-1");
            return Task.FromResult(response);
        }))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new SmsIrSmsProvider(
            new SmsIrOptions { ApiKey = "test-key", LineNumber = "3000" }, client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "fixture test"));

        Assert.Equal(1, attempts);
        Assert.False(result.IsSuccess);
        Assert.Equal(SmsSubmissionStatus.Rejected, result.SubmissionStatus);
        SmsGatewayError error = Assert.IsType<SmsGatewayError>(result.Error);
        Assert.True(error.IsTransient);
        Assert.Equal((HttpStatusCode)429, error.HttpStatusCode);
        Assert.Equal(TimeSpan.FromSeconds(30), error.RetryAfter);
        Assert.Equal("rate-request-1", error.ProviderRequestId);
        Assert.Equal(SmsFailureStage.ProviderRejected, error.FailureStage);
        Assert.False(error.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsRetrySafety.Safe, error.RetrySafety);
        Assert.True(error.CanRetrySafely);
        Assert.True(result.CanRetrySafely);
        Assert.False(result.RequestMayHaveBeenAccepted);
    }

    private static async Task AssertAcceptedAsync(
        string fixturePath,
        Func<HttpClient, ISmsProvider> factory,
        string expectedProvider,
        string? expectedReference)
    {
        string body = ReadFixture(fixturePath);
        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body)
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        ISmsProvider provider = factory(client);
        try
        {
            SmsSendResult result = await provider.SendTextAsync(
                new SmsTextMessage(new[] { "09120000000" }, "fixture test"));

            Assert.True(result.IsSuccess);
            Assert.Equal(SmsSubmissionStatus.Accepted, result.SubmissionStatus);
            Assert.Equal(expectedProvider, result.ProviderId);
            Assert.Null(result.Error);
            if (expectedReference != null)
            {
                Assert.Contains(expectedReference, result.References);
            }
        }
        finally
        {
            (provider as IDisposable)?.Dispose();
        }
    }

    private static string ReadFixture(string relativePath)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Fixtures", relativePath.Replace('/', Path.DirectorySeparatorChar));
        return File.ReadAllText(path);
    }

    private sealed class DelegateHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _callback;

        public DelegateHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
        {
            _callback = callback;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return _callback(request, cancellationToken);
        }
    }
}
