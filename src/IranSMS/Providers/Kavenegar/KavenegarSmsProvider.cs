using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Infrastructure;

namespace IranSMS.Providers.Kavenegar
{
    /// <summary>Submits normal and lookup-pattern SMS messages through Kavenegar.</summary>
    public sealed class KavenegarSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "return.message" };
        private static readonly string[] PatternReferencePaths = { "entries[0].messageid" };
        private readonly KavenegarOptions _options;

        /// <summary>Initializes a Kavenegar provider.</summary>
        public KavenegarSmsProvider(
            KavenegarOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("kavenegar", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new KavenegarOptions(options);
        }

        /// <inheritdoc />
        public string Id => "kavenegar";

        /// <inheritdoc />
        public string DisplayName => "Kavenegar";

        /// <inheritdoc />
        public bool SupportsPattern => true;

        /// <inheritdoc />
        public async Task<SmsSendResult> SendTextAsync(
            SmsTextMessage message,
            CancellationToken cancellationToken = default)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            Validate(requireSender: true);
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) +
                Uri.EscapeDataString(_options.ApiKey) +
                "/sms/send.json";
            var form = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("sender", _options.SenderNumber),
                new KeyValuePair<string, string>("receptor", string.Join(",", recipients)),
                new KeyValuePair<string, string>("message", message.Text)
            };

            try
            {
                SmsHttpResponse response = await PostFormAsync(
                    url,
                    form,
                    null,
                    "send.text",
                    cancellationToken).ConfigureAwait(false);
                JToken? responseJson = response.Json;
                int status = ReadStatus(responseJson);
                string providerMessage = SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths);
                if (response.IsSuccessStatusCode && status == 200)
                {
                    IEnumerable<string> references = responseJson == null
                        ? Enumerable.Empty<string>()
                        : responseJson.SelectTokens("entries[*].messageid")
                            .Select(static token => token.ToString())
                            .Take(recipients.Count);
                    return new SmsSendResult(
                        Id,
                        recipients.Count,
                        references: references,
                        providerMessage: providerMessage);
                }

                string? code = status == 0 ? null : status.ToString(CultureInfo.InvariantCulture);
                SmsGatewayError error = SmsProviderSupport.CreateGatewayError(response, providerMessage, code);
                return new SmsSendResult(
                    Id,
                    recipients.Count,
                    SmsProviderSupport.FailAll(recipients, providerMessage, code, response),
                    providerMessage: providerMessage,
                    error: error);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (SmsProviderSupport.IsRecoverableGatewayException(exception))
            {
                SmsGatewayError error = SmsProviderSupport.CreateGatewayError(exception);
                return new SmsSendResult(
                    Id,
                    recipients.Count,
                    SmsProviderSupport.FailAll(recipients, exception),
                    providerMessage: error.Message,
                    error: error);
            }
        }

        /// <inheritdoc />
        public async Task<SmsSendResult> SendPatternAsync(
            SmsPatternMessage message,
            CancellationToken cancellationToken = default)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            Validate(requireSender: false);
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) +
                Uri.EscapeDataString(_options.ApiKey) +
                "/verify/lookup.json";

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var form = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("receptor", recipient),
                    new KeyValuePair<string, string>("template", message.TemplateCode)
                };

                foreach (SmsPatternParameter parameter in message.Parameters)
                {
                    string name = parameter.Name.Equals("token0", StringComparison.OrdinalIgnoreCase)
                        ? "token"
                        : parameter.Name;
                    string value = parameter.Value;
                    if (!name.Equals("token10", StringComparison.OrdinalIgnoreCase) &&
                        !name.Equals("token20", StringComparison.OrdinalIgnoreCase))
                    {
                        value = value.Replace(" ", "-").Replace("\u200c", "-");
                    }

                    form.Add(new KeyValuePair<string, string>(name, value));
                }

                try
                {
                    SmsHttpResponse response = await PostFormAsync(
                        url,
                        form,
                        null,
                        "send.pattern",
                        cancellationToken).ConfigureAwait(false);
                    JToken? responseJson = response.Json;
                    int status = ReadStatus(responseJson);
                    if (response.IsSuccessStatusCode && status == 200)
                    {
                        string? reference = JsonValue.FirstString(responseJson, PatternReferencePaths);
                        if (reference is string messageReference && !string.IsNullOrWhiteSpace(messageReference))
                        {
                            references.Add(messageReference);
                        }

                        continue;
                    }

                    string providerMessage = SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths);
                    string? code = status == 0 ? null : status.ToString(CultureInfo.InvariantCulture);
                    SmsGatewayError error = SmsProviderSupport.CreateGatewayError(response, providerMessage, code);
                    aggregateError ??= error;
                    failures.Add(SmsProviderSupport.Failure(recipient, providerMessage, code, response));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception) when (SmsProviderSupport.IsRecoverableGatewayException(exception))
                {
                    SmsGatewayError error = SmsProviderSupport.CreateGatewayError(exception);
                    aggregateError ??= error;
                    failures.Add(SmsProviderSupport.Failure(recipient, exception));
                }
            }

            return new SmsSendResult(Id, recipients.Count, failures, references, error: aggregateError);
        }

        private static int ReadStatus(JToken? json)
        {
            JToken? token = json?.SelectToken("return.status", false);
            return token == null ? 0 : token.Value<int>();
        }

        private void Validate(bool requireSender)
        {
            SmsProviderSupport.Require(_options.ApiKey, "Kavenegar API key is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "Kavenegar base URL is required.");
            if (requireSender)
            {
                SmsProviderSupport.Require(_options.SenderNumber, "Kavenegar sender number is required for normal SMS.");
            }
        }
    }
}
