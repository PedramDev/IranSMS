using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Abstractions;
using IranSMS.Infrastructure;
using IranSMS.Models;

namespace IranSMS.Providers.Ghasedak
{
    /// <summary>Submits bulk and OTP-template SMS messages through Ghasedak.</summary>
    public sealed class GhasedakSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "message", "result.message" };
        private readonly GhasedakOptions _options;

        /// <summary>Initializes a Ghasedak provider.</summary>
        public GhasedakSmsProvider(
            GhasedakOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("ghasedak", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new GhasedakOptions(options);
        }

        /// <inheritdoc />
        public string Id => "ghasedak";

        /// <inheritdoc />
        public string DisplayName => "Ghasedak";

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
            var payload = new Dictionary<string, object>
            {
                { "sendDate", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) },
                { "Sender", _options.SenderNumber },
                { "receptor", string.Join(",", recipients) },
                { "message", message.Text },
                { "checkId", Guid.NewGuid().ToString("N") }
            };

            return await SendRequestAsync(
                "Send/Bulk",
                payload,
                recipients,
                "send.text",
                cancellationToken).ConfigureAwait(false);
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
            var allParameters = message.Parameters.Select(static parameter => new Dictionary<string, string>
            {
                { "param", parameter.Name },
                { "value", parameter.Value }
            }).ToList();
            var payload = new Dictionary<string, object>
            {
                { "template", message.TemplateCode },
                { "type", "1" },
                { "receptor", string.Join(",", recipients) },
                { "allparam", allParameters }
            };

            return await SendRequestAsync(
                "Send/NewOTP",
                payload,
                recipients,
                "send.pattern",
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<SmsSendResult> SendRequestAsync(
            string endpoint,
            object payload,
            IReadOnlyList<string> recipients,
            string operation,
            CancellationToken cancellationToken)
        {
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + endpoint;
            var headers = new Dictionary<string, string>
            {
                { "Accept", "application/json" },
                { "ApiKey", _options.ApiKey },
                { "agent", string.IsNullOrWhiteSpace(_options.Agent) ? "IranSMS" : _options.Agent }
            };

            try
            {
                SmsHttpResponse response = await PostJsonAsync(
                    url,
                    payload,
                    headers,
                    operation,
                    cancellationToken).ConfigureAwait(false);
                JToken? responseJson = response.Json;
                bool success = responseJson != null && JsonValue.IsTruthy(responseJson["isSuccess"]);
                string providerMessage = SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths);
                if (response.IsSuccessStatusCode && success)
                {
                    var references = new List<string>();
                    if (responseJson != null)
                    {
                        references.AddRange(responseJson.SelectTokens("$..messageId")
                            .Select(static token => token.ToString())
                            .Take(recipients.Count));
                        int remaining = Math.Max(0, recipients.Count - references.Count);
                        references.AddRange(responseJson.SelectTokens("$..messageid")
                            .Select(static token => token.ToString())
                            .Take(remaining));
                    }

                    return new SmsSendResult(
                        Id,
                        recipients.Count,
                        references: references,
                        providerMessage: providerMessage);
                }

                SmsGatewayError error = SmsProviderSupport.CreateGatewayError(response, providerMessage);
                return new SmsSendResult(
                    Id,
                    recipients.Count,
                    SmsProviderSupport.FailAll(recipients, providerMessage, response: response),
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

        private void Validate(bool requireSender)
        {
            SmsProviderSupport.Require(_options.ApiKey, "Ghasedak API key is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "Ghasedak base URL is required.");
            if (requireSender)
            {
                SmsProviderSupport.Require(_options.SenderNumber, "Ghasedak sender number is required for bulk SMS.");
            }
        }
    }
}
