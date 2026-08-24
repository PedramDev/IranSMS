using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using IranSMS.Providers.Kavenegar;
using IranSMS.Diagnostics;
using IranSMS.Models;

namespace IranSMS.Tests;

public sealed class CredentialRedactionTests
{
    [Fact]
    public async Task TelemetryAndResults_DoNotExposeCredentialsRecipientsOrMessageContent()
    {
        string apiKey = string.Concat("credential-", "marker-DO-NOT-LEAK");
        const string recipient = "09129998877";
        const string message = "message-marker-DO-NOT-LEAK";
        var observedValues = new ConcurrentBag<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SmsDiagnostics.ActivitySourceName,
            Sample = static (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                foreach (KeyValuePair<string, object?> tag in activity.TagObjects)
                {
                    observedValues.Add(tag.Key);
                    if (tag.Value != null)
                    {
                        observedValues.Add(tag.Value.ToString() ?? string.Empty);
                    }
                }
            }
        };
        ActivitySource.AddActivityListener(listener);

        using var client = new HttpClient(new DelegateHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.InternalServerError)
            {
                Content = new StringContent("<html>provider-secret-body</html>")
            })))
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        using var provider = new KavenegarSmsProvider(
            new KavenegarOptions { ApiKey = apiKey, SenderNumber = "1000" },
            client);

        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { recipient }, message));

        observedValues.Add(result.ProviderMessage ?? string.Empty);
        observedValues.Add(result.Error?.Message ?? string.Empty);
        observedValues.Add(result.Error?.ProviderCode ?? string.Empty);
        foreach (SmsRecipientFailure failure in result.Failures)
        {
            observedValues.Add(failure.Message);
            observedValues.Add(failure.Code ?? string.Empty);
        }

        string combined = string.Join("\n", observedValues);
        Assert.DoesNotContain(apiKey, combined, StringComparison.Ordinal);
        Assert.DoesNotContain(recipient, combined, StringComparison.Ordinal);
        Assert.DoesNotContain(message, combined, StringComparison.Ordinal);
        Assert.DoesNotContain("provider-secret-body", combined, StringComparison.Ordinal);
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
