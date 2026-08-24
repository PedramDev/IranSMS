using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Infrastructure;

namespace IranSMS.Providers.IpPanel
{
    /// <summary>Submits web-service and pattern SMS messages through IPPanel.</summary>
    public sealed class IpPanelSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "meta.message", "message" };
        private static readonly string[] ReferencePaths = { "data.message_id", "data.messageId", "data.id" };
        private readonly IpPanelOptions _options;

        /// <summary>Initializes an IPPanel provider.</summary>
        public IpPanelSmsProvider(
            IpPanelOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("ippanel", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new IpPanelOptions(options);
        }

        /// <inheritdoc />
        public string Id => "ippanel";

        /// <inheritdoc />
        public string DisplayName => "IPPanel";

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

            Validate();
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var payload = new Dictionary<string, object>
            {
                { "sending_type", "webservice" },
                { "from_number", _options.SenderNumber },
                { "message", message.Text },
                { "params", new Dictionary<string, object> { { "recipients", recipients } } }
            };

            return await SendSingleRequestAsync(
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

            Validate();
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (SmsPatternParameter parameter in message.Parameters)
                {
                    parameters[parameter.Name] = parameter.Value;
                }

                string[] singleRecipient = { recipient };
                var payload = new Dictionary<string, object>
                {
                    { "sending_type", "pattern" },
                    { "from_number", _options.SenderNumber },
                    { "code", message.TemplateCode },
                    { "params", parameters },
                    { "recipients", singleRecipient }
                };

                SmsSendResult result = await SendSingleRequestAsync(
                    payload,
                    singleRecipient,
                    "send.pattern",
                    cancellationToken).ConfigureAwait(false);
                failures.AddRange(result.Failures);
                references.AddRange(result.References);
                aggregateError ??= result.Error;
            }

            return new SmsSendResult(Id, recipients.Count, failures, references, error: aggregateError);
        }

        private async Task<SmsSendResult> SendSingleRequestAsync(
            object payload,
            IReadOnlyList<string> recipients,
            string operation,
            CancellationToken cancellationToken)
        {
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "api/send";
            var headers = new Dictionary<string, string>
            {
                { "Authorization", _options.ApiKey },
                { "Accept", "application/json" }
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
                bool success = responseJson != null && JsonValue.IsTruthy(responseJson.SelectToken("meta.status", false));
                string providerMessage = SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths);
                if (response.IsSuccessStatusCode && success)
                {
                    string? reference = JsonValue.FirstString(responseJson, ReferencePaths);
                    IEnumerable<string>? responseReferences = null;
                    if (reference is string messageReference && !string.IsNullOrWhiteSpace(messageReference))
                    {
                        responseReferences = new List<string> { messageReference };
                    }

                    return new SmsSendResult(
                        Id,
                        recipients.Count,
                        references: responseReferences,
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

        private void Validate()
        {
            SmsProviderSupport.Require(_options.ApiKey, "IPPanel API key is required.");
            SmsProviderSupport.Require(_options.SenderNumber, "IPPanel sender number is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "IPPanel base URL is required.");
        }
    }
}
