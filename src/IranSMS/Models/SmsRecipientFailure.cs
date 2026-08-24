using System;
using System.Net;
using IranSMS.Utilities;

namespace IranSMS.Models
{
    /// <summary>Describes a rejected recipient and its safe diagnostic metadata.</summary>
    public sealed class SmsRecipientFailure
    {
        /// <summary>Initializes a recipient failure.</summary>
        /// <param name="recipient">The recipient associated with the failure.</param>
        /// <param name="message">A safe diagnostic message.</param>
        /// <param name="code">The provider-specific error code.</param>
        /// <param name="httpStatusCode">The HTTP status code, when available.</param>
        /// <param name="isTransient">Whether a later attempt may succeed.</param>
        /// <param name="retryAfter">The provider-requested delay before another attempt.</param>
        /// <param name="providerRequestId">A provider request or correlation identifier.</param>
        /// <param name="failureStage">The stage at which the operation failed.</param>
        /// <param name="requestMayHaveBeenAccepted">Whether the gateway may already have accepted the request.</param>
        /// <param name="retrySafety">Whether repeating the request is known to be duplication-safe.</param>
        public SmsRecipientFailure(
            string recipient,
            string message,
            string? code = null,
            HttpStatusCode? httpStatusCode = null,
            bool isTransient = false,
            TimeSpan? retryAfter = null,
            string? providerRequestId = null,
            SmsFailureStage failureStage = SmsFailureStage.Unknown,
            bool requestMayHaveBeenAccepted = false,
            SmsRetrySafety retrySafety = SmsRetrySafety.Unknown)
        {
            Recipient = DiagnosticText.Limit(recipient ?? string.Empty, DiagnosticText.MaximumRecipientCharacters) ?? string.Empty;
            Message = DiagnosticText.Limit(message ?? "Unknown gateway error.", DiagnosticText.MaximumProviderMessageCharacters)
                ?? "Unknown gateway error.";
            Code = DiagnosticText.Limit(code, DiagnosticText.MaximumFailureCodeCharacters);
            HttpStatusCode = httpStatusCode;
            IsTransient = isTransient;
            RetryAfter = retryAfter;
            ProviderRequestId = DiagnosticText.Limit(providerRequestId, DiagnosticText.MaximumReferenceCharacters);
            FailureStage = failureStage;
            RequestMayHaveBeenAccepted = requestMayHaveBeenAccepted;
            RetrySafety = retrySafety;
        }

        /// <summary>Gets the recipient associated with the failure.</summary>
        public string Recipient { get; }

        /// <summary>Gets a safe diagnostic message.</summary>
        public string Message { get; }

        /// <summary>Gets the provider-specific error code, when available.</summary>
        public string? Code { get; }

        /// <summary>Gets the HTTP status code, when available.</summary>
        public HttpStatusCode? HttpStatusCode { get; }

        /// <summary>Gets whether a later attempt may succeed.</summary>
        public bool IsTransient { get; }

        /// <summary>Gets the provider-requested delay before retrying.</summary>
        public TimeSpan? RetryAfter { get; }

        /// <summary>Gets a provider request or correlation identifier.</summary>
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
