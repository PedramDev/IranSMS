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
    /// <summary>Submits web-service and pattern SMS messages through FarazSms.</summary>
    public sealed class FarazSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "meta.message", "message" };
        private static readonly string[] ReferencePaths = { "data.message_id", "data.messageId", "data.id" };
        private readonly FarazSmsOptions _options;

        /// <summary>Initializes an FarazSms provider.</summary>
        public FarazSmsProvider(
            FarazSmsOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("FarazSms", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new FarazSmsOptions(options);
        }

        /// <inheritdoc />
        public string Id => "FarazSms";

        /// <inheritdoc />
        public string DisplayName => "FarazSms";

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
                { "line_number", _options.SenderNumber },
                { "number_format", FormatNumberToString(_options.NumberFormat) },
                { "text", message.Text },
                { "recipients", new Dictionary<string, object> { { "recipients", recipients } } }
            };

            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "ws/v1/sms/simple";

            return await SendSingleRequestAsync(
                url,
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
                    { "code", message.TemplateCode },
                    { "attributes", parameters },
                    { "recipient", singleRecipient },
                    { "number_format", FormatNumberToString(_options.NumberFormat) },
                    { "line_number", _options.SenderNumber },
                };

                string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "ws/v1/sms/pattern";

                SmsSendResult result = await SendSingleRequestAsync(
                    url,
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
            string url,
            object payload,
            IReadOnlyList<string> recipients,
            string operation,
            CancellationToken cancellationToken)
        {
           
            var headers = new Dictionary<string, string>
            {
                { "Api-Key", _options.ApiKey },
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
                bool success = responseJson != null && JsonValue.IsTruthy(responseJson.SelectToken("status", false));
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
            SmsProviderSupport.Require(_options.ApiKey, "FarazSms API key is required.");
            SmsProviderSupport.Require(_options.SenderNumber, "FarazSms sender number is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "FarazSms base URL is required.");
        }

        /// <summary>
        /// format number to string value
        /// </summary>
        /// <param name="numberFormat"></param>
        /// <returns></returns>
        private static string FormatNumberToString(FarazSmsNumberFormat numberFormat)
        {
            string result = numberFormat switch
            {
                FarazSmsNumberFormat.Persian => "persian",
                _ => "English",
            };

            return result;
        }
    }
}
