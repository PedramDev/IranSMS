using System.Net;
using IranSMS.Models;
using IranSMS.Providers.FarazSms;
using Newtonsoft.Json.Linq;

namespace IranSMS.Tests;

public sealed class FarazSmsProviderTests
{
    [Fact]
    public async Task SendTextAsync_PostsSimpleSmsWithApiKeyHeader()
    {
        HttpRequestMessage? observed = null;
        string? observedBody = null;
        using var client = new HttpClient(new DelegateHandler(async (request, cancellationToken) =>
        {
            observed = request;
            observedBody = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"status\":\"success\",\"message\":\"\",\"data\":{\"id\":6976329,\"type\":\"simple\",\"status\":\"in-queue\"}}")
            };
        }))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new FarazSmsSmsProvider(
            new FarazSmsOptions { ApiKey = "test-key", SenderNumber = "90008361" },
            client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "hello"));

        Assert.True(result.IsSuccess);
        Assert.Equal("farazsms", result.ProviderId);
        Assert.Contains("6976329", result.References);
        Assert.NotNull(observed);
        Assert.Equal(HttpMethod.Post, observed!.Method);
        Assert.Equal("https://api.farazsms.com/ws/v1/sms/simple", observed.RequestUri?.ToString());
        Assert.Equal("test-key", observed.Headers.GetValues("Api-Key").Single());
        Assert.Equal("application/json", observed.Headers.Accept.Single().MediaType);
        Assert.False(observed.Headers.Contains("Authorization"));
        JObject payload = JObject.Parse(observedBody!);
        Assert.Equal("hello", payload.Value<string>("text"));
        Assert.Equal("90008361", payload.Value<string>("line_number"));
        Assert.Equal("english", payload.Value<string>("number_format"));
        Assert.Equal(new[] { "09120000000" }, payload["recipients"]!.Values<string>().ToArray());
    }

    [Fact]
    public async Task SendPatternAsync_PostsPatternSmsPerRecipient()
    {
        var bodies = new List<string>();
        var urls = new List<string>();
        int requestNumber = 0;
        using var client = new HttpClient(new DelegateHandler(async (request, cancellationToken) =>
        {
            requestNumber++;
            urls.Add(request.RequestUri!.ToString());
            bodies.Add(request.Content == null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));
            Assert.Equal("test-key", request.Headers.GetValues("Api-Key").Single());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"status\":\"success\",\"message\":\"\",\"data\":{\"id\":" + requestNumber + ",\"type\":\"pattern\",\"status\":\"in-queue\"}}")
            };
        }))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new FarazSmsSmsProvider(
            new FarazSmsOptions { ApiKey = "test-key", SenderNumber = "90008361" },
            client);

        SmsSendResult result = await provider.SendPatternAsync(
            new SmsPatternMessage(
                new[] { "09120000000", "09120000001" },
                "otp-code",
                new[] { new SmsPatternParameter("code", "123456") }));

        Assert.True(result.IsSuccess);
        Assert.Equal(2, urls.Count);
        Assert.All(urls, url => Assert.Equal("https://api.farazsms.com/ws/v1/sms/pattern", url));
        Assert.Equal(new[] { "1", "2" }, result.References);
        JObject first = JObject.Parse(bodies[0]);
        Assert.Equal("otp-code", first.Value<string>("code"));
        Assert.Equal("09120000000", first.Value<string>("recipient"));
        Assert.Equal("90008361", first.Value<string>("line_number"));
        Assert.Equal("english", first.Value<string>("number_format"));
        Assert.Equal("123456", first["attributes"]!.Value<string>("code"));
        JObject second = JObject.Parse(bodies[1]);
        Assert.Equal("09120000001", second.Value<string>("recipient"));
    }

    [Fact]
    public async Task GatewayErrorStatus_IsRejected()
    {
        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"status\":\"error\",\"message\":\"Auth required\",\"data\":null}")
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new FarazSmsSmsProvider(
            new FarazSmsOptions { ApiKey = "test-key", SenderNumber = "90008361" },
            client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "hello"));

        Assert.False(result.IsSuccess);
        Assert.Equal(SmsSubmissionStatus.Rejected, result.SubmissionStatus);
        Assert.Equal("Auth required", result.Error?.Message);
        Assert.Equal("error", result.Error?.ProviderCode);
    }

    [Fact]
    public async Task Provider_UsesSnapshotOfMutableOptions()
    {
        string? observedApiKey = null;
        using var client = new HttpClient(new DelegateHandler((request, _) =>
        {
            observedApiKey = request.Headers.GetValues("Api-Key").Single();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    "{\"status\":\"success\",\"message\":\"\",\"data\":{\"id\":1}}")
            });
        }));
        var options = new FarazSmsOptions
        {
            ApiKey = "original-key",
            SenderNumber = "90008361"
        };
        using var provider = new FarazSmsSmsProvider(options, client);
        options.ApiKey = "mutated-key";

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "test"));

        Assert.True(result.IsSuccess);
        Assert.Equal("original-key", observedApiKey);
    }

    [Fact]
    public async Task MissingSenderNumber_IsRejectedBeforeTheRequest()
    {
        int requests = 0;
        using var client = new HttpClient(new DelegateHandler((_, _) =>
        {
            requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }));
        using var provider = new FarazSmsSmsProvider(
            new FarazSmsOptions { ApiKey = "test-key" },
            client);

        await Assert.ThrowsAsync<Exceptions.SmsConfigurationException>(() =>
            provider.SendTextAsync(new SmsTextMessage(new[] { "09120000000" }, "test")));

        Assert.Equal(0, requests);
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
