using System;
using System.Net;
using IranSMS.Utilities;

namespace IranSMS.Models
{
    /// <summary>Contains structured, redacted details about a gateway or transport failure.</summary>
    public sealed class SmsGatewayError
    {
        /// <summary>Initializes a structured gateway error.</summary>
        /// <param name="message">A safe diagnostic message that does not contain credentials or message content.</param>
        /// <param name="providerCode">The provider-specific error code, when available.</param>
        /// <param name="httpStatusCode">The HTTP status code, when an HTTP response was received.</param>
        /// <param name="isTransient">Whether a later attempt may succeed. This does not mean retrying is duplication-safe.</param>
        /// <param name="retryAfter">The provider-requested delay before another attempt.</param>
        /// <param name="providerRequestId">A provider-generated request or correlation identifier.</param>
        /// <param name="failureStage">The stage at which the operation failed.</param>
        /// <param name="requestMayHaveBeenAccepted">Whether the gateway may already have accepted the request.</param>
        /// <param name="retrySafety">Whether repeating the request is known to be duplication-safe.</param>
        public SmsGatewayError(
            string message,
            string? providerCode = null,
            HttpStatusCode? httpStatusCode = null,
            bool isTransient = false,
            TimeSpan? retryAfter = null,
            string? providerRequestId = null,
            SmsFailureStage failureStage = SmsFailureStage.Unknown,
            bool requestMayHaveBeenAccepted = false,
            SmsRetrySafety retrySafety = SmsRetrySafety.Unknown)
        {
            Message = DiagnosticText.Limit(message ?? "Unknown gateway error.", DiagnosticText.MaximumProviderMessageCharacters)
                ?? "Unknown gateway error.";
            ProviderCode = DiagnosticText.Limit(providerCode, DiagnosticText.MaximumFailureCodeCharacters);
            HttpStatusCode = httpStatusCode;
            IsTransient = isTransient;
            RetryAfter = retryAfter;
            ProviderRequestId = DiagnosticText.Limit(providerRequestId, DiagnosticText.MaximumReferenceCharacters);
            FailureStage = failureStage;
            RequestMayHaveBeenAccepted = requestMayHaveBeenAccepted;
            RetrySafety = retrySafety;
        }

        /// <summary>Gets a safe human-readable error message.</summary>
        public string Message { get; }

        /// <summary>Gets the provider-specific error code, when available.</summary>
        public string? ProviderCode { get; }

        /// <summary>Gets the HTTP status code, when an HTTP response was received.</summary>
        public HttpStatusCode? HttpStatusCode { get; }

        /// <summary>Gets whether a later attempt may succeed.</summary>
        public bool IsTransient { get; }

        /// <summary>Gets the provider-requested delay before another attempt.</summary>
        public TimeSpan? RetryAfter { get; }

        /// <summary>Gets the provider request or correlation identifier, when available.</summary>
        public string? ProviderRequestId { get; }

        /// <summary>Gets the stage at which the operation failed.</summary>
        public SmsFailureStage FailureStage { get; }

        /// <summary>Gets whether the gateway may already have accepted the request.</summary>
        public bool RequestMayHaveBeenAccepted { get; }

        /// <summary>Gets whether repeating the request is known to be duplication-safe.</summary>
        public SmsRetrySafety RetrySafety { get; }

        /// <summary>Gets whether the request is known to be safe to retry without duplicating an accepted message.</summary>
        public bool CanRetrySafely => RetrySafety == SmsRetrySafety.Safe;
    }
}
