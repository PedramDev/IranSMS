using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using IranSMS.Utilities;

namespace IranSMS.Models
{
    /// <summary>Represents the gateway submission outcome for one send operation.</summary>
    /// <remarks>A successful result means the gateway accepted the submission; it does not prove handset delivery.</remarks>
    public sealed class SmsSendResult
    {
        /// <summary>Initializes an SMS submission result.</summary>
        /// <param name="providerId">The stable provider identifier.</param>
        /// <param name="recipientCount">The number of unique recipients submitted.</param>
        /// <param name="failures">Recipient-specific failures.</param>
        /// <param name="references">Provider message, batch, or request references.</param>
        /// <param name="providerMessage">A bounded, safe provider message.</param>
        /// <param name="error">Structured aggregate error metadata.</param>
        public SmsSendResult(
            string providerId,
            int recipientCount,
            IEnumerable<SmsRecipientFailure>? failures = null,
            IEnumerable<string>? references = null,
            string? providerMessage = null,
            SmsGatewayError? error = null)
        {
            if (string.IsNullOrWhiteSpace(providerId))
            {
                throw new ArgumentException("Provider id is required.", nameof(providerId));
            }

            if (recipientCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(recipientCount));
            }

            ProviderId = DiagnosticText.Limit(providerId.Trim(), DiagnosticText.MaximumProviderIdCharacters)
                ?? throw new ArgumentException("Provider id is required.", nameof(providerId));
            RecipientCount = recipientCount;
            Failures = new ReadOnlyCollection<SmsRecipientFailure>((failures ?? Enumerable.Empty<SmsRecipientFailure>())
                .Where(static item => item != null)
                .Take(recipientCount)
                .ToList());
            References = new ReadOnlyCollection<string>((references ?? Enumerable.Empty<string>())
                .Where(static item => !string.IsNullOrWhiteSpace(item))
                .Select(static item => DiagnosticText.Limit(item.Trim(), DiagnosticText.MaximumReferenceCharacters) ?? string.Empty)
                .Where(static item => item.Length > 0)
                .Distinct(StringComparer.Ordinal)
                .Take(Math.Max(recipientCount, 1))
                .ToList());
            ProviderMessage = DiagnosticText.Limit(providerMessage, DiagnosticText.MaximumProviderMessageCharacters);
            Error = error;
            SubmissionStatus = DetermineStatus(recipientCount, Failures.Count);
        }

        /// <summary>Gets the stable provider identifier.</summary>
        public string ProviderId { get; }

        /// <summary>Gets the number of unique recipients submitted.</summary>
        public int RecipientCount { get; }

        /// <summary>Gets recipient-specific failures.</summary>
        public IReadOnlyList<SmsRecipientFailure> Failures { get; }

        /// <summary>Gets provider message, batch, or request references.</summary>
        public IReadOnlyList<string> References { get; }

        /// <summary>Gets a bounded, safe provider message.</summary>
        public string? ProviderMessage { get; }

        /// <summary>Gets structured aggregate error metadata.</summary>
        public SmsGatewayError? Error { get; }

        /// <summary>Gets the gateway submission status.</summary>
        public SmsSubmissionStatus SubmissionStatus { get; }

        /// <summary>Gets whether every recipient was accepted by the gateway.</summary>
        public bool IsSuccess => SubmissionStatus == SmsSubmissionStatus.Accepted;

        /// <summary>Gets whether only part of the recipient set was accepted.</summary>
        public bool IsPartialSuccess => SubmissionStatus == SmsSubmissionStatus.PartiallyAccepted;

        /// <summary>Gets the number of rejected recipients.</summary>
        public int FailureCount => Failures.Count;

        /// <summary>Gets the number of recipients accepted by the gateway.</summary>
        public int SuccessCount => Math.Max(0, RecipientCount - FailureCount);

        /// <summary>Gets whether any part of the submission may already have been accepted.</summary>
        public bool RequestMayHaveBeenAccepted =>
            SuccessCount > 0 ||
            Error?.RequestMayHaveBeenAccepted == true ||
            Failures.Any(static failure => failure.RequestMayHaveBeenAccepted);

        /// <summary>Gets whether repeating the complete submission is known to be duplication-safe.</summary>
        /// <remarks>Partial success is never safe to retry as a whole because accepted recipients could receive duplicates.</remarks>
        public bool CanRetrySafely =>
            SubmissionStatus == SmsSubmissionStatus.Rejected &&
            Error?.CanRetrySafely == true &&
            Failures.All(static failure => failure.CanRetrySafely);

        private static SmsSubmissionStatus DetermineStatus(int recipientCount, int failureCount)
        {
            if (recipientCount == 0)
            {
                return SmsSubmissionStatus.Unknown;
            }

            if (failureCount == 0)
            {
                return SmsSubmissionStatus.Accepted;
            }

            return failureCount >= recipientCount
                ? SmsSubmissionStatus.Rejected
                : SmsSubmissionStatus.PartiallyAccepted;
        }
    }
}
