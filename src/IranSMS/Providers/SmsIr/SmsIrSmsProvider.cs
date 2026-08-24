using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using IranSMS.Exceptions;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Infrastructure;

namespace IranSMS.Providers.SmsIr
{
    /// <summary>Submits bulk and verify-pattern SMS messages through SMS.ir.</summary>
    public sealed class SmsIrSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] GatewayMessagePaths = { "message", "title" };
        private static readonly string[] PackIdPaths = { "data.packId", "packId" };
        private static readonly string[] MessageIdPaths = { "data.messageId", "messageId", "data.id" };
        private readonly SmsIrOptions _options;

        /// <summary>Initializes an SMS.ir provider.</summary>
        public SmsIrSmsProvider(
            SmsIrOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("smsir", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new SmsIrOptions(options);
        }

        /// <inheritdoc />
        public string Id => "smsir";

        /// <inheritdoc />
        public string DisplayName => "SMS.ir";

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

            Validate(requireLine: true);
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            int batchSize = _options.BulkBatchSize;
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "send/bulk";
            Dictionary<string, string> headers = CreateHeaders();

            for (int offset = 0; offset < recipients.Count; offset += batchSize)
            {
                cancellationToken.ThrowIfCancellationRequested();
                List<string> batch = recipients.Skip(offset).Take(batchSize).ToList();
                var payload = new Dictionary<string, object>
                {
                    { "lineNumber", SmsProviderSupport.NumberOrString(_options.LineNumber) },
                    { "messageText", message.Text },
                    { "mobiles", batch }
                };

                try
                {
                    SmsHttpResponse response = await PostJsonAsync(
                        url,
                        payload,
                        headers,
                        "send.text",
                        cancellationToken).ConfigureAwait(false);
                    JToken? responseJson = response.Json;
                    int status = ReadStatus(responseJson);
                    string providerMessage = SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths);
                    string? packId = JsonValue.FirstString(responseJson, PackIdPaths);
                    if (response.IsSuccessStatusCode && (!string.IsNullOrWhiteSpace(packId) || status == 1))
                    {
                        if (packId is string packReference && !string.IsNullOrWhiteSpace(packReference))
                        {
                            references.Add(packReference);
                        }

                        continue;
                    }

                    string? code = status == 0 ? null : status.ToString(CultureInfo.InvariantCulture);
                    SmsGatewayError error = SmsProviderSupport.CreateGatewayError(response, providerMessage, code);
                    aggregateError ??= error;
                    failures.AddRange(SmsProviderSupport.FailAll(batch, providerMessage, code, response));
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception exception) when (SmsProviderSupport.IsRecoverableGatewayException(exception))
                {
                    SmsGatewayError error = SmsProviderSupport.CreateGatewayError(exception);
                    aggregateError ??= error;
                    failures.AddRange(SmsProviderSupport.FailAll(batch, exception));
                }
            }

            return new SmsSendResult(Id, recipients.Count, failures, references, error: aggregateError);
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

            Validate(requireLine: false);
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "send/verify";
            Dictionary<string, string> headers = CreateHeaders();

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var parameters = message.Parameters.Select(static parameter => new Dictionary<string, string>
                {
                    { "name", parameter.Name },
                    { "value", parameter.Value }
                }).ToList();
                var payload = new Dictionary<string, object>
                {
                    { "mobile", recipient },
                    { "templateId", SmsProviderSupport.NumberOrString(message.TemplateCode) },
                    { "parameters", parameters }
                };

                try
                {
                    SmsHttpResponse response = await PostJsonAsync(
                        url,
                        payload,
                        headers,
                        "send.pattern",
                        cancellationToken).ConfigureAwait(false);
                    JToken? responseJson = response.Json;
                    int status = ReadStatus(responseJson);
                    string? reference = JsonValue.FirstString(responseJson, MessageIdPaths);
                    if (response.IsSuccessStatusCode && (!string.IsNullOrWhiteSpace(reference) || status == 1))
                    {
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
            JToken? token = json?["status"];
            return token == null ? 0 : token.Value<int>();
        }

        private void Validate(bool requireLine)
        {
            SmsProviderSupport.Require(_options.ApiKey, "SMS.ir API key is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "SMS.ir base URL is required.");
            if (_options.BulkBatchSize < 1 || _options.BulkBatchSize > 100)
            {
                throw new SmsConfigurationException("SMS.ir bulk batch size must be between 1 and 100.");
            }

            if (requireLine)
            {
                SmsProviderSupport.Require(_options.LineNumber, "SMS.ir line number is required for bulk SMS.");
            }
        }

        private Dictionary<string, string> CreateHeaders()
        {
            return new Dictionary<string, string>
            {
                { "X-API-KEY", _options.ApiKey },
                { "Accept", "application/json" }
            };
        }
    }
}
