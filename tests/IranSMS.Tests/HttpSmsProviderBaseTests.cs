using System.Net;
using System.Net.Http;
using IranSMS.Exceptions;
using IranSMS.Infrastructure;

namespace IranSMS.Tests;

public sealed class HttpSmsProviderBaseTests
{
    [Fact]
    public async Task InternalTimeout_IsReportedSeparatelyFromCallerCancellation()
    {
        using var client = CreateClient(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            RequestTimeout = TimeSpan.FromMilliseconds(25)
        });

        SmsRequestTimeoutException exception = await Assert.ThrowsAsync<SmsRequestTimeoutException>(
            () => provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));

        Assert.Equal(TimeSpan.FromMilliseconds(25), exception.Timeout);
    }

    [Fact]
    public async Task CallerCancellation_RemainsOperationCanceledException()
    {
        using var client = CreateClient(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            RequestTimeout = TimeSpan.FromSeconds(5)
        });
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(25));

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.PostJsonAsync(new { value = "test" }, cancellation.Token));

        Assert.IsNotType<SmsRequestTimeoutException>(exception);
    }

    [Fact]
    public async Task InjectedHttpClientTimeout_IsNormalizedToSmsTimeout()
    {
        using var client = CreateClient(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        client.Timeout = TimeSpan.FromMilliseconds(25);
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            RequestTimeout = Timeout.InfiniteTimeSpan
        });

        SmsRequestTimeoutException exception = await Assert.ThrowsAsync<SmsRequestTimeoutException>(
            () => provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));

        Assert.Equal(TimeSpan.FromMilliseconds(25), exception.Timeout);
    }

    [Fact]
    public async Task ShorterInjectedClientTimeout_IsReportedAsEffectiveTimeout()
    {
        using var client = CreateClient(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        client.Timeout = TimeSpan.FromMilliseconds(25);
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            RequestTimeout = TimeSpan.FromSeconds(5)
        });

        SmsRequestTimeoutException exception = await Assert.ThrowsAsync<SmsRequestTimeoutException>(
            () => provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));

        Assert.Equal(TimeSpan.FromMilliseconds(25), exception.Timeout);
    }

    [Fact]
    public async Task CircularPayload_ReturnsRequestSerializationException()
    {
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());
        var payload = new CircularPayload();
        payload.Self = payload;

        await Assert.ThrowsAsync<SmsRequestSerializationException>(
            () => provider.PostJsonAsync(payload, CancellationToken.None));
    }

    [Fact]
    public async Task DeclaredOversizedResponse_IsRejectedBeforeBodyRead()
    {
        var content = new TrackingByteArrayContent(new byte[2048]);
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content
        }));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxResponseContentBytes = 1024
        });

        await Assert.ThrowsAsync<SmsResponseTooLargeException>(
            () => provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));

        Assert.True(content.IsDisposed);
    }

    [Fact]
    public async Task ChunkedOversizedResponse_IsRejectedWhileStreaming()
    {
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new UnknownLengthContent(new byte[2048])
        }));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxResponseContentBytes = 1024
        });

        await Assert.ThrowsAsync<SmsResponseTooLargeException>(
            () => provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));
    }

    [Fact]
    public async Task OversizedRequest_IsRejectedBeforeNetworkCall()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxRequestContentBytes = 1024
        });

        await Assert.ThrowsAsync<SmsRequestTooLargeException>(
            () => provider.PostJsonAsync(new { value = new string('x', 2048) }, CancellationToken.None));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task FormPayload_IsUtf8PercentEncodedWithoutUnboundedFrameworkBuffering()
    {
        string? observedBody = null;
        using var client = CreateClient(async (request, token) =>
        {
            observedBody = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            };
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        await provider.PostFormAsync(
            new[]
            {
                new KeyValuePair<string, string>("space", "a b"),
                new KeyValuePair<string, string>("persian", "سلام")
            },
            CancellationToken.None);

        Assert.Equal("space=a+b&persian=%D8%B3%D9%84%D8%A7%D9%85", observedBody);
    }

    [Fact]
    public async Task FormEncoding_PreservesSurrogatePairsAcrossEncoderChunks()
    {
        string? observedBody = null;
        using var client = CreateClient(async (request, token) =>
        {
            observedBody = await request.Content!.ReadAsStringAsync(token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            };
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());
        string value = new string('a', 1023) + "😀";

        await provider.PostFormAsync(
            new[] { new KeyValuePair<string, string>("value", value) },
            CancellationToken.None);

        string encodedBody = Assert.IsType<string>(observedBody);
        Assert.StartsWith("value=" + new string('a', 1023), encodedBody);
        Assert.EndsWith("%F0%9F%98%80", encodedBody);
    }

    [Fact]
    public async Task PercentEncodedFormSize_IsBoundedBeforeNetworkCall()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxRequestContentBytes = 1024
        });

        await Assert.ThrowsAsync<SmsRequestTooLargeException>(() => provider.PostFormAsync(
            new[] { new KeyValuePair<string, string>("message", new string('س', 400)) },
            CancellationToken.None));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task ExcessivelyDeepJson_IsNotMaterialized()
    {
        string body = new string('[', 70) + "0" + new string(']', 70);
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(body)
        }));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        SmsHttpResponse response = await provider.PostJsonAsync(new { value = "test" }, CancellationToken.None);

        Assert.Null(response.Json);
        Assert.Equal(body, response.Body);
    }

    [Fact]
    public void InvalidHttpOptions_AreRejectedDuringProviderConstruction()
    {
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));

        Assert.Throws<ArgumentOutOfRangeException>(() => new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxConcurrentRequests = 0
        }));
    }

    [Fact]
    public async Task ResponseAndContent_AreDisposedAfterReading()
    {
        var content = new TrackingByteArrayContent(System.Text.Encoding.UTF8.GetBytes("{\"ok\":true}"));
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = content
        }));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        SmsHttpResponse response = await provider.PostJsonAsync(new { value = "test" }, CancellationToken.None);

        Assert.NotNull(response.Json);
        Assert.True(content.IsDisposed);
    }

    [Fact]
    public async Task HeaderInjection_IsRejectedBeforeNetworkCall()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        await Assert.ThrowsAsync<ArgumentException>(() => provider.PostJsonWithHeadersAsync(
            new Dictionary<string, string> { { "X-API-Key", "safe\r\ninjected: true" } },
            CancellationToken.None));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task ConcurrentRequests_AreBoundedPerProviderInstance()
    {
        int activeRequests = 0;
        int maximumActiveRequests = 0;
        using var client = CreateClient(async (_, token) =>
        {
            int active = Interlocked.Increment(ref activeRequests);
            UpdateMaximum(ref maximumActiveRequests, active);
            try
            {
                await Task.Delay(30, token);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{}")
                };
            }
            finally
            {
                Interlocked.Decrement(ref activeRequests);
            }
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxConcurrentRequests = 2
        });

        Task<SmsHttpResponse>[] requests = Enumerable.Range(0, 10)
            .Select(index => provider.PostJsonAsync(new { index }, CancellationToken.None))
            .ToArray();
        await Task.WhenAll(requests);

        Assert.InRange(maximumActiveRequests, 1, 2);
    }

    [Fact]
    public async Task InjectedHttpClient_IsNotDisposedByProvider()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            });
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        await provider.PostJsonAsync(new { value = "first" }, CancellationToken.None);
        using HttpResponseMessage secondResponse = await client.GetAsync("https://unit.test/second");

        Assert.True(secondResponse.IsSuccessStatusCode);
        Assert.Equal(2, requestCount);
    }


    [Fact]
    public async Task HttpUrl_IsRejectedByDefault()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            provider.PostJsonToUrlAsync("http://unit.test/send", CancellationToken.None));

        Assert.Equal(0, requestCount);
    }

    [Fact]
    public async Task HttpUrl_CanBeEnabledExplicitlyForControlledLegacyEndpoints()
    {
        using var client = CreateClient((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{}")
        }));
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions { RequireHttps = false });

        SmsHttpResponse response = await provider.PostJsonToUrlAsync("http://unit.test/send", CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RetryAfterAndRequestId_AreCapturedWithoutReadingSensitiveHeaders()
    {
        using var client = CreateClient((_, _) =>
        {
            var response = new HttpResponseMessage((HttpStatusCode)429)
            {
                Content = new StringContent("{\"message\":\"rate limited\"}")
            };
            response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(12));
            response.Headers.TryAddWithoutValidation("x-request-id", "request-123");
            return Task.FromResult(response);
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());

        SmsHttpResponse response = await provider.PostJsonAsync(new { value = "test" }, CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(12), response.RetryAfter);
        Assert.Equal("request-123", response.ProviderRequestId);
    }

    [Fact]
    public async Task DisposedProvider_RejectsNewRequestsWithoutDisposingClient()
    {
        int requestCount = 0;
        using var client = CreateClient((_, _) =>
        {
            requestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions());
        provider.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            provider.PostJsonAsync(new { value = "test" }, CancellationToken.None));
        using HttpResponseMessage response = await client.GetAsync("https://unit.test/still-alive");

        Assert.Equal(1, requestCount);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }


    [Fact]
    public async Task DisposeWhileRequestIsQueued_AllowsInflightRequestAndRejectsQueuedRequest()
    {
        var firstRequestEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstRequest = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        int requestCount = 0;
        using var client = CreateClient(async (_, cancellationToken) =>
        {
            int current = Interlocked.Increment(ref requestCount);
            if (current == 1)
            {
                firstRequestEntered.TrySetResult(true);
                await releaseFirstRequest.Task.WaitAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{}")
            };
        });
        var provider = new TestHttpProvider(client, new SmsHttpClientOptions
        {
            MaxConcurrentRequests = 1
        });

        Task<SmsHttpResponse> inFlight = provider.PostJsonAsync(new { value = "first" }, CancellationToken.None);
        await firstRequestEntered.Task;
        Task<SmsHttpResponse> queued = provider.PostJsonAsync(new { value = "second" }, CancellationToken.None);

        provider.Dispose();
        releaseFirstRequest.TrySetResult(true);

        SmsHttpResponse response = await inFlight;
        await Assert.ThrowsAsync<ObjectDisposedException>(() => queued);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, requestCount);
    }


    private static void UpdateMaximum(ref int target, int candidate)
    {
        int current;
        do
        {
            current = Volatile.Read(ref target);
            if (candidate <= current)
            {
                return;
            }
        }
        while (Interlocked.CompareExchange(ref target, candidate, current) != current);
    }

    private static HttpClient CreateClient(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
    {
        return new HttpClient(new DelegateHandler(callback))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    private sealed class TestHttpProvider : HttpSmsProviderBase
    {
        public TestHttpProvider(HttpClient httpClient, SmsHttpClientOptions options)
            : base("test", httpClient, options)
        {
        }

        public Task<SmsHttpResponse> PostJsonAsync(object payload, CancellationToken cancellationToken)
        {
            return base.PostJsonAsync("https://unit.test/send", payload, null, cancellationToken);
        }

        public Task<SmsHttpResponse> PostJsonToUrlAsync(string url, CancellationToken cancellationToken)
        {
            return base.PostJsonAsync(url, new { value = "test" }, null, cancellationToken);
        }

        public Task<SmsHttpResponse> PostJsonWithHeadersAsync(
            IDictionary<string, string> headers,
            CancellationToken cancellationToken)
        {
            return base.PostJsonAsync("https://unit.test/send", new { value = "test" }, headers, cancellationToken);
        }

        public Task<SmsHttpResponse> PostFormAsync(
            IEnumerable<KeyValuePair<string, string>> values,
            CancellationToken cancellationToken)
        {
            return base.PostFormAsync("https://unit.test/send", values, null, cancellationToken);
        }
    }

    private sealed class CircularPayload
    {
        public CircularPayload? Self { get; set; }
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

    private sealed class TrackingByteArrayContent : ByteArrayContent
    {
        public TrackingByteArrayContent(byte[] content)
            : base(content)
        {
        }

        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                IsDisposed = true;
            }

            base.Dispose(disposing);
        }
    }

    private sealed class UnknownLengthContent : HttpContent
    {
        private readonly byte[] _content;

        public UnknownLengthContent(byte[] content)
        {
            _content = content;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            return stream.WriteAsync(_content, 0, _content.Length);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }

        protected override Task<Stream> CreateContentReadStreamAsync()
        {
            return Task.FromResult<Stream>(new MemoryStream(_content, writable: false));
        }
    }
}
