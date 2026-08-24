using System.Net;
using System.Net.Http;
using IranSMS.Infrastructure;
using IranSMS.Providers.Kavenegar;
using IranSMS.Providers.SmsIr;
using IranSMS.Models;

namespace IranSMS.Tests;

public sealed class ProviderSafetyTests
{
    [Fact]
    public async Task Provider_UsesSnapshotOfMutableOptions()
    {
        string? observedApiKey = null;
        using var client = new HttpClient(new DelegateHandler((request, _) =>
        {
            observedApiKey = request.Headers.GetValues("X-API-KEY").Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":1,\"data\":{\"packId\":\"p-1\"}}")
            });
        }));
        var options = new SmsIrOptions
        {
            ApiKey = "original-key",
            LineNumber = "3000"
        };
        var provider = new SmsIrSmsProvider(options, client);
        options.ApiKey = "mutated-key";

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "test"));

        Assert.True(result.IsSuccess);
        Assert.Equal("original-key", observedApiKey);
    }


    [Fact]
    public async Task SmsIr_InvalidBatchSize_IsRejectedInsteadOfSilentlyClamped()
    {
        int requests = 0;
        using var client = new HttpClient(new DelegateHandler((_, _) =>
        {
            requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        using var provider = new SmsIrSmsProvider(new SmsIrOptions
        {
            ApiKey = "test-key",
            LineNumber = "3000",
            BulkBatchSize = 0
        }, client);

        await Assert.ThrowsAsync<Exceptions.SmsConfigurationException>(() =>
            provider.SendTextAsync(new SmsTextMessage(new[] { "09120000000" }, "test")));

        Assert.Equal(0, requests);
    }

    [Fact]
    public async Task Provider_PreservesCallerCancellation()
    {
        using var client = new HttpClient(new DelegateHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        var provider = new KavenegarSmsProvider(
            new KavenegarOptions
            {
                ApiKey = "unit-test-key",
                SenderNumber = "1000"
            },
            client,
            new SmsHttpClientOptions { RequestTimeout = TimeSpan.FromSeconds(5) });
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(25));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "test"),
            cancellation.Token));
    }

    [Fact]
    public async Task TransportFailure_IsNotRetriedAutomatically()
    {
        int requestCount = 0;
        using var client = new HttpClient(new DelegateHandler((_, _) =>
        {
            requestCount++;
            throw new HttpRequestException("sensitive transport detail");
        }))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        var provider = new KavenegarSmsProvider(new KavenegarOptions
        {
            ApiKey = "unit-test-key",
            SenderNumber = "1000"
        }, client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "test"));

        Assert.Equal(1, requestCount);
        Assert.False(result.IsSuccess);
        Assert.Equal("network_error", result.Failures[0].Code);
        Assert.DoesNotContain("sensitive transport detail", result.Failures[0].Message);
        Assert.DoesNotContain("unit-test-key", result.Failures[0].Message);
        SmsGatewayError error = Assert.IsType<SmsGatewayError>(result.Error);
        Assert.Equal(SmsFailureStage.SendingRequest, error.FailureStage);
        Assert.True(error.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsRetrySafety.Unsafe, error.RetrySafety);
        Assert.False(error.CanRetrySafely);
        Assert.False(result.CanRetrySafely);
        Assert.True(result.RequestMayHaveBeenAccepted);
    }

    [Fact]
    public void OversizedRecipientValue_IsRejectedBeforeProviderUse()
    {
        Assert.Throws<ArgumentException>(() => new SmsTextMessage(
            new[] { new string('1', 257) },
            "test"));
    }

    [Fact]
    public void DiagnosticFields_AreBounded()
    {
        var failure = new SmsRecipientFailure(
            new string('1', 1000),
            new string('x', 10000),
            new string('c', 1000));
        var result = new SmsSendResult(
            "test",
            1,
            new[] { failure },
            new[] { new string('r', 5000) },
            new string('m', 10000));

        Assert.True(failure.Recipient.Length <= 256);
        Assert.True(failure.Message.Length <= 4096);
        Assert.True(failure.Code!.Length <= 512);
        Assert.True(result.References[0].Length <= 1024);
        Assert.True(result.ProviderMessage!.Length <= 4096);
    }

    [Fact]
    public void PreflightFailure_IsMarkedSafeToRetry()
    {
        var error = new SmsGatewayError(
            "Request validation failed.",
            providerCode: "request_too_large",
            failureStage: SmsFailureStage.Validation,
            requestMayHaveBeenAccepted: false,
            retrySafety: SmsRetrySafety.Safe);

        Assert.True(error.CanRetrySafely);
        Assert.False(error.RequestMayHaveBeenAccepted);
        Assert.Equal(SmsFailureStage.Validation, error.FailureStage);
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
