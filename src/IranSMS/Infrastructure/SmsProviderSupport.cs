using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using IranSMS.Models;
using IranSMS.Exceptions;
using IranSMS.Utilities;

namespace IranSMS.Infrastructure
{
    internal static class SmsProviderSupport
    {
        public static void Require(string? value, string message)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new SmsConfigurationException(message);
            }
        }

        public static IReadOnlyList<string> NormalizeIranianLocal(IEnumerable<string> recipients)
        {
            if (recipients == null)
            {
                throw new ArgumentNullException(nameof(recipients));
            }

            return recipients.Select(IranianPhoneNumber.NormalizeLocalOrOriginal)
                .Distinct(StringComparer.Ordinal)
                .ToList()
                .AsReadOnly();
        }

        public static IReadOnlyList<string> NormalizeIranianInternational(IEnumerable<string> recipients)
        {
            if (recipients == null)
            {
                throw new ArgumentNullException(nameof(recipients));
            }

            return recipients.Select(IranianPhoneNumber.NormalizeInternationalOrOriginal)
                .Distinct(StringComparer.Ordinal)
                .ToList()
                .AsReadOnly();
        }

        public static IEnumerable<SmsRecipientFailure> FailAll(
            IEnumerable<string> recipients,
            string message,
            string? code = null,
            SmsHttpResponse? response = null)
        {
            if (recipients == null)
            {
                throw new ArgumentNullException(nameof(recipients));
            }

            if (response == null)
            {
                return recipients.Select(recipient => new SmsRecipientFailure(
                    recipient,
                    message,
                    code,
                    failureStage: SmsFailureStage.ProviderRejected,
                    retrySafety: SmsRetrySafety.Safe));
            }

            SmsGatewayError error = CreateGatewayError(response, message, code);
            return recipients.Select(recipient => ToRecipientFailure(recipient, error));
        }

        public static IEnumerable<SmsRecipientFailure> FailAll(IEnumerable<string> recipients, Exception exception)
        {
            if (recipients == null)
            {
                throw new ArgumentNullException(nameof(recipients));
            }

            SmsGatewayError error = CreateGatewayError(exception);
            return recipients.Select(recipient => ToRecipientFailure(recipient, error));
        }

        public static SmsRecipientFailure Failure(string recipient, Exception exception)
        {
            return ToRecipientFailure(recipient, CreateGatewayError(exception));
        }

        public static SmsRecipientFailure Failure(
            string recipient,
            string message,
            string? code,
            SmsHttpResponse response)
        {
            if (response == null)
            {
                throw new ArgumentNullException(nameof(response));
            }

            return ToRecipientFailure(recipient, CreateGatewayError(response, message, code));
        }

        public static SmsGatewayError CreateGatewayError(
            SmsHttpResponse response,
            string message,
            string? providerCode = null)
        {
            if (response == null)
            {
                throw new ArgumentNullException(nameof(response));
            }

            JToken? responseJson = response.Json;
            bool invalidResponse = responseJson == null;
            string? normalizedProviderCode = string.IsNullOrWhiteSpace(providerCode) && invalidResponse
                ? "invalid_response"
                : providerCode;
            int statusCode = (int)response.StatusCode;
            bool requestMayHaveBeenAccepted =
                (invalidResponse && response.IsSuccessStatusCode) ||
                statusCode >= 500;
            SmsFailureStage failureStage = invalidResponse
                ? SmsFailureStage.ParsingResponse
                : SmsFailureStage.ProviderRejected;
            SmsRetrySafety retrySafety = DetermineHttpRetrySafety(
                response.StatusCode,
                requestMayHaveBeenAccepted,
                invalidResponse);

            return new SmsGatewayError(
                message,
                normalizedProviderCode,
                response.StatusCode,
                IsTransientStatus(response.StatusCode),
                response.RetryAfter,
                response.ProviderRequestId,
                failureStage,
                requestMayHaveBeenAccepted,
                retrySafety);
        }

        public static SmsGatewayError CreateGatewayError(Exception exception)
        {
            if (exception == null)
            {
                throw new ArgumentNullException(nameof(exception));
            }

            FailureMetadata metadata = GetFailureMetadata(exception);
            return new SmsGatewayError(
                GetSafeExceptionMessage(exception),
                GetExceptionCode(exception),
                null,
                IsTransientException(exception),
                null,
                null,
                metadata.Stage,
                metadata.RequestMayHaveBeenAccepted,
                metadata.RetrySafety);
        }

        public static string GetGatewayMessage(SmsHttpResponse response, params string[] jsonPaths)
        {
            if (response == null)
            {
                throw new ArgumentNullException(nameof(response));
            }

            JToken? responseJson = response.Json;
            string? providerMessage = JsonValue.FirstString(responseJson, jsonPaths);
            if (!string.IsNullOrWhiteSpace(providerMessage))
            {
                return DiagnosticText.Limit(providerMessage, DiagnosticText.MaximumProviderMessageCharacters)
                    ?? "The SMS gateway rejected the request.";
            }

            return responseJson == null
                ? "The SMS gateway returned an unexpected non-JSON response."
                : "The SMS gateway rejected the request without a diagnostic message.";
        }

        public static bool IsRecoverableGatewayException(Exception exception)
        {
            return exception is SmsRequestTimeoutException ||
                exception is SmsResponseTooLargeException ||
                exception is SmsRequestTooLargeException ||
                exception is SmsRequestSerializationException ||
                exception is SmsTransportException ||
                exception is JsonException ||
                exception is FormatException ||
                exception is InvalidCastException ||
                exception is OverflowException;
        }

        public static string GetSafeExceptionMessage(Exception? exception)
        {
            if (exception == null)
            {
                return "Unknown gateway error.";
            }

            if (exception is SmsRequestTimeoutException ||
                exception is SmsResponseTooLargeException ||
                exception is SmsRequestTooLargeException ||
                exception is SmsRequestSerializationException ||
                exception is SmsTransportException ||
                exception is SmsConfigurationException)
            {
                return DiagnosticText.Limit(exception.Message, DiagnosticText.MaximumProviderMessageCharacters)
                    ?? "Unknown gateway error.";
            }

            if (exception is JsonException)
            {
                return "The SMS gateway returned malformed JSON.";
            }

            return "The SMS gateway request could not be processed. Error type: " + exception.GetType().Name + ".";
        }

        public static string GetExceptionCode(Exception exception)
        {
            if (exception is SmsRequestTimeoutException)
            {
                return "timeout";
            }

            if (exception is SmsResponseTooLargeException)
            {
                return "response_too_large";
            }

            if (exception is SmsRequestTooLargeException)
            {
                return "request_too_large";
            }

            if (exception is SmsRequestSerializationException)
            {
                return "request_serialization_error";
            }

            if (exception is SmsTransportException)
            {
                return "network_error";
            }

            if (exception is JsonException)
            {
                return "invalid_json";
            }

            return "gateway_processing_error";
        }

        public static bool IsTransientStatus(HttpStatusCode statusCode)
        {
            int code = (int)statusCode;
            return code == 408 || code == 425 || code == 429 || code == 500 || code == 502 || code == 503 || code == 504;
        }

        public static string EnsureTrailingSlash(string value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            return value.EndsWith("/", StringComparison.Ordinal) ? value : value + "/";
        }

        public static object NumberOrString(string value)
        {
            long numeric;
            return long.TryParse(value, out numeric) ? (object)numeric : value;
        }

        private static SmsRetrySafety DetermineHttpRetrySafety(
            HttpStatusCode statusCode,
            bool requestMayHaveBeenAccepted,
            bool invalidResponse)
        {
            if (requestMayHaveBeenAccepted)
            {
                return SmsRetrySafety.Unsafe;
            }

            if (invalidResponse && (int)statusCode >= 500)
            {
                return SmsRetrySafety.Unknown;
            }

            int code = (int)statusCode;
            if (code == 408 || code == 425 || code == 429 || (code >= 400 && code < 500))
            {
                return SmsRetrySafety.Safe;
            }

            return code >= 500 ? SmsRetrySafety.Unknown : SmsRetrySafety.Safe;
        }

        private static FailureMetadata GetFailureMetadata(Exception exception)
        {
            if (exception is SmsTransportException transport)
            {
                return new FailureMetadata(
                    transport.FailureStage,
                    transport.RequestMayHaveBeenAccepted,
                    transport.RetrySafety);
            }

            if (exception is SmsRequestTimeoutException timeout)
            {
                return new FailureMetadata(
                    timeout.FailureStage,
                    timeout.RequestMayHaveBeenAccepted,
                    timeout.RetrySafety);
            }

            if (exception is SmsRequestTooLargeException)
            {
                return new FailureMetadata(SmsFailureStage.Validation, false, SmsRetrySafety.Safe);
            }

            if (exception is SmsRequestSerializationException)
            {
                return new FailureMetadata(SmsFailureStage.Serialization, false, SmsRetrySafety.Safe);
            }

            if (exception is SmsResponseTooLargeException)
            {
                return new FailureMetadata(SmsFailureStage.ReadingResponse, true, SmsRetrySafety.Unsafe);
            }

            if (exception is JsonException || exception is FormatException || exception is InvalidCastException || exception is OverflowException)
            {
                return new FailureMetadata(SmsFailureStage.ParsingResponse, true, SmsRetrySafety.Unsafe);
            }

            return new FailureMetadata(SmsFailureStage.Unknown, false, SmsRetrySafety.Unknown);
        }

        private static bool IsTransientException(Exception exception)
        {
            return exception is SmsRequestTimeoutException || exception is SmsTransportException;
        }

        private static SmsRecipientFailure ToRecipientFailure(string recipient, SmsGatewayError error)
        {
            return new SmsRecipientFailure(
                recipient,
                error.Message,
                error.ProviderCode,
                error.HttpStatusCode,
                error.IsTransient,
                error.RetryAfter,
                error.ProviderRequestId,
                error.FailureStage,
                error.RequestMayHaveBeenAccepted,
                error.RetrySafety);
        }

        private readonly struct FailureMetadata
        {
            public FailureMetadata(
                SmsFailureStage stage,
                bool requestMayHaveBeenAccepted,
                SmsRetrySafety retrySafety)
            {
                Stage = stage;
                RequestMayHaveBeenAccepted = requestMayHaveBeenAccepted;
                RetrySafety = retrySafety;
            }

            public SmsFailureStage Stage { get; }

            public bool RequestMayHaveBeenAccepted { get; }

            public SmsRetrySafety RetrySafety { get; }
        }
    }
}
