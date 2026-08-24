using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Exceptions;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Infrastructure;

namespace IranSMS.Providers.Bale
{
    /// <summary>Sends Bale messages to phone numbers. This is not a carrier SMS gateway.</summary>
    public sealed class BaleMessageProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "message", "description" };
        private readonly BaleOptions _options;

        /// <summary>Initializes a Bale messenger provider.</summary>
        public BaleMessageProvider(
            BaleOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("bale", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new BaleOptions(options);
        }

        /// <inheritdoc />
        public string Id => "bale";

        /// <inheritdoc />
        public string DisplayName => "Bale Messenger";

        /// <inheritdoc />
        public bool SupportsPattern => false;

        /// <inheritdoc />
        public async Task<SmsSendResult> SendTextAsync(
            SmsTextMessage message,
            CancellationToken cancellationToken = default)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            Validate();
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianInternational(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            var headers = new Dictionary<string, string>
            {
                { "api-access-key", _options.ApiKey },
                { "Accept", "application/json" }
            };

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                string requestId = Guid.NewGuid().ToString("D");
                var payload = new Dictionary<string, object>
                {
                    { "request_id", requestId },
                    { "bot_id", _options.BotId },
                    { "phone_number", recipient },
                    { "message_data", new Dictionary<string, object>
                        {
                            { "message", new Dictionary<string, string> { { "text", message.Text } } }
                        }
                    }
                };

                try
                {
                    SmsHttpResponse response = await PostJsonAsync(
                        _options.Endpoint,
                        payload,
                        headers,
                        "send.text",
                        cancellationToken).ConfigureAwait(false);
                    JToken? responseJson = response.Json;
                    if (responseJson != null &&
                        responseJson.Type == JTokenType.String &&
                        responseJson.ToString() == "invalid_access_key")
                    {
                        SmsGatewayError error = SmsProviderSupport.CreateGatewayError(
                            response,
                            "Invalid Bale API key.",
                            "invalid_access_key");
                        aggregateError ??= error;
                        failures.Add(SmsProviderSupport.Failure(
                            recipient,
                            "Invalid Bale API key.",
                            "invalid_access_key",
                            response));
                        continue;
                    }

                    JToken? errors = responseJson?["error_data"];
                    if (response.IsSuccessStatusCode && (errors == null || !errors.Any()))
                    {
                        references.Add(requestId);
                        continue;
                    }

                    string providerMessage = errors == null
                        ? SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths)
                        : string.Join(" | ", errors.Select(static item => FormatError(item)));
                    SmsGatewayError gatewayError = SmsProviderSupport.CreateGatewayError(response, providerMessage);
                    aggregateError ??= gatewayError;
                    failures.Add(SmsProviderSupport.Failure(recipient, providerMessage, null, response));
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

        /// <inheritdoc />
        public Task<SmsSendResult> SendPatternAsync(
            SmsPatternMessage message,
            CancellationToken cancellationToken = default)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            throw new NotSupportedException("Bale message provider does not support SMS patterns.");
        }


        private static string FormatError(JToken item)
        {
            JToken? codeToken = item["code"];
            JToken? descriptionToken = item["description"];
            string code = codeToken?.ToString() ?? "-1";
            string description = descriptionToken?.ToString() ?? "Unknown";
            return code + ": " + description;
        }

        private void Validate()
        {
            SmsProviderSupport.Require(_options.ApiKey, "Bale API key is required.");
            if (_options.BotId <= 0)
            {
                throw new SmsConfigurationException("Bale bot id must be greater than zero.");
            }

            SmsProviderSupport.Require(_options.Endpoint, "Bale endpoint is required.");
        }
    }
}
