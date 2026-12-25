using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Infrastructure;

namespace IranSMS.Providers.FarazSms
{
    /// <summary>Submits simple and pattern SMS messages through Faraz SMS.</summary>
    public sealed class FarazSmsSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "message", "data.message" };
        private static readonly string[] ReferencePaths = { "data.id", "data.Id" };
        private readonly FarazSmsOptions _options;

        /// <summary>Initializes a Faraz SMS provider.</summary>
        public FarazSmsSmsProvider(
            FarazSmsOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("farazsms", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new FarazSmsOptions(options);
        }

        /// <inheritdoc />
        public string Id => "farazsms";

        /// <inheritdoc />
        public string DisplayName => "Faraz SMS";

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
                { "text", message.Text },
                { "recipients", recipients },
                { "line_number", _options.SenderNumber },
                { "number_format", "english" }
            };

            return await SendSingleRequestAsync(
                "ws/v1/sms/simple",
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
                var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (SmsPatternParameter parameter in message.Parameters)
                {
                    attributes[parameter.Name] = parameter.Value;
                }

                string[] singleRecipient = { recipient };
                var payload = new Dictionary<string, object>
                {
                    { "code", message.TemplateCode },
                    { "attributes", attributes },
                    { "recipient", recipient },
                    { "line_number", _options.SenderNumber },
                    { "number_format", "english" }
                };

                SmsSendResult result = await SendSingleRequestAsync(
                    "ws/v1/sms/pattern",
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
            string endpoint,
            object payload,
            IReadOnlyList<string> recipients,
            string operation,
            CancellationToken cancellationToken)
        {
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + endpoint;
            Dictionary<string, string> headers = CreateHeaders();

            try
            {
                SmsHttpResponse response = await PostJsonAsync(
                    url,
                    payload,
                    headers,
                    operation,
                    cancellationToken).ConfigureAwait(false);
                JToken? responseJson = response.Json;
                bool success = responseJson != null && JsonValue.IsTruthy(responseJson["status"]);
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

                string? code = JsonValue.FirstString(responseJson, "status");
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

        private void Validate()
        {
            SmsProviderSupport.Require(_options.ApiKey, "Faraz SMS API key is required.");
            SmsProviderSupport.Require(_options.SenderNumber, "Faraz SMS sender number is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "Faraz SMS base URL is required.");
        }

        private Dictionary<string, string> CreateHeaders()
        {
            return new Dictionary<string, string>
            {
                { "Api-Key", _options.ApiKey },
                { "Accept", "application/json" }
            };
        }
    }
}
