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

namespace IranSMS.Providers.MeliPayamak
{
    /// <summary>Submits normal and base-service-number messages through MeliPayamak.</summary>
    public sealed class MeliPayamakSmsProvider : HttpSmsProviderBase, ISmsProvider
    {
        private static readonly string[] ValuePaths = { "Value", "value" };
        private static readonly string[] StatusPaths = { "StrRetStatus", "strRetStatus", "RetStatus", "retStatus" };
        private static readonly string[] GatewayMessagePaths = { "StrRetStatus", "message" };
        private readonly MeliPayamakOptions _options;

        /// <summary>Initializes a MeliPayamak provider.</summary>
        public MeliPayamakSmsProvider(
            MeliPayamakOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
            : base("melipayamak", httpClient, httpOptions)
        {
            _options = options == null
                ? throw new ArgumentNullException(nameof(options))
                : new MeliPayamakOptions(options);
        }

        /// <inheritdoc />
        public string Id => "melipayamak";

        /// <inheritdoc />
        public string DisplayName => "MeliPayamak";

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
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "SendSMS";

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var payload = new Dictionary<string, object>
                {
                    { "username", _options.Username },
                    { "password", _options.PasswordOrApiKey },
                    { "from", _options.SenderNumber },
                    { "to", recipient },
                    { "text", message.Text },
                    { "isflash", false }
                };

                SmsGatewayError? error = await SendRecipientAsync(
                    url,
                    payload,
                    recipient,
                    failures,
                    references,
                    "send.text",
                    cancellationToken).ConfigureAwait(false);
                aggregateError ??= error;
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

            Validate(requireSender: false);
            IReadOnlyList<string> recipients = SmsProviderSupport.NormalizeIranianLocal(message.Recipients);
            var failures = new List<SmsRecipientFailure>();
            var references = new List<string>();
            SmsGatewayError? aggregateError = null;
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "BaseServiceNumber";
            string values = string.Join(";", message.Parameters.Select(static parameter => parameter.Value));

            foreach (string recipient in recipients)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var payload = new Dictionary<string, object>
                {
                    { "username", _options.Username },
                    { "password", _options.PasswordOrApiKey },
                    { "to", recipient },
                    { "text", values },
                    { "bodyId", SmsProviderSupport.NumberOrString(message.TemplateCode) }
                };

                SmsGatewayError? error = await SendRecipientAsync(
                    url,
                    payload,
                    recipient,
                    failures,
                    references,
                    "send.pattern",
                    cancellationToken).ConfigureAwait(false);
                aggregateError ??= error;
            }

            return new SmsSendResult(Id, recipients.Count, failures, references, error: aggregateError);
        }

        /// <summary>Gets the account credit reported by MeliPayamak.</summary>
        /// <param name="cancellationToken">Cancels waiting and network I/O.</param>
        /// <returns>The credit value, or zero when the gateway does not provide a numeric value.</returns>
        public async Task<decimal> GetCreditAsync(CancellationToken cancellationToken = default)
        {
            Validate(requireSender: false);
            string url = SmsProviderSupport.EnsureTrailingSlash(_options.BaseUrl) + "GetCredit";
            var payload = new Dictionary<string, object>
            {
                { "username", _options.Username },
                { "password", _options.PasswordOrApiKey }
            };

            SmsHttpResponse response = await PostJsonAsync(
                url,
                payload,
                null,
                "account.credit",
                cancellationToken).ConfigureAwait(false);
            JToken? responseJson = response.Json;
            string? value = JsonValue.FirstString(responseJson, ValuePaths);
            return decimal.TryParse(
                value,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal credit)
                ? credit
                : 0m;
        }

        private async Task<SmsGatewayError?> SendRecipientAsync(
            string url,
            object payload,
            string recipient,
            List<SmsRecipientFailure> failures,
            List<string> references,
            string operation,
            CancellationToken cancellationToken)
        {
            try
            {
                SmsHttpResponse response = await PostJsonAsync(
                    url,
                    payload,
                    null,
                    operation,
                    cancellationToken).ConfigureAwait(false);
                JToken? responseJson = response.Json;
                string? value = JsonValue.FirstString(responseJson, ValuePaths);
                if (response.IsSuccessStatusCode && value != null && value.Length > 15)
                {
                    references.Add(value);
                    return null;
                }

                string? status = JsonValue.FirstString(responseJson, StatusPaths);
                string providerMessage = !string.IsNullOrWhiteSpace(value)
                    ? "Gateway error: " + value
                    : (!string.IsNullOrWhiteSpace(status)
                        ? "Gateway error: " + status
                        : SmsProviderSupport.GetGatewayMessage(response, GatewayMessagePaths));
                string? code = !string.IsNullOrWhiteSpace(status) ? status : value;
                SmsGatewayError error = SmsProviderSupport.CreateGatewayError(response, providerMessage, code);
                failures.Add(SmsProviderSupport.Failure(recipient, providerMessage, code, response));
                return error;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (SmsProviderSupport.IsRecoverableGatewayException(exception))
            {
                SmsGatewayError error = SmsProviderSupport.CreateGatewayError(exception);
                failures.Add(SmsProviderSupport.Failure(recipient, exception));
                return error;
            }
        }

        private void Validate(bool requireSender)
        {
            SmsProviderSupport.Require(_options.Username, "MeliPayamak username is required.");
            SmsProviderSupport.Require(_options.PasswordOrApiKey, "MeliPayamak password or API key is required.");
            SmsProviderSupport.Require(_options.BaseUrl, "MeliPayamak base URL is required.");
            if (requireSender)
            {
                SmsProviderSupport.Require(_options.SenderNumber, "MeliPayamak sender number is required for normal SMS.");
            }
        }
    }
}
