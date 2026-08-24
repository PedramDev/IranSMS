using System;
using System.Globalization;
using IranSMS.Models;

namespace IranSMS.Exceptions
{
    /// <summary>Represents an SMS gateway request that exceeded an HTTP timeout.</summary>
    public sealed class SmsRequestTimeoutException : TimeoutException
    {
        /// <summary>Initializes a timeout exception with conservative retry metadata.</summary>
        /// <param name="timeout">The effective timeout, when known.</param>
        /// <param name="innerException">The underlying cancellation exception.</param>
        public SmsRequestTimeoutException(TimeSpan? timeout, Exception innerException)
            : this(
                timeout,
                innerException,
                SmsFailureStage.AwaitingResponse,
                requestMayHaveBeenAccepted: true,
                SmsRetrySafety.Unsafe)
        {
        }

        /// <summary>Initializes a timeout exception.</summary>
        /// <param name="timeout">The effective timeout, when known.</param>
        /// <param name="innerException">The underlying cancellation exception.</param>
        /// <param name="failureStage">The stage at which timeout occurred.</param>
        /// <param name="requestMayHaveBeenAccepted">Whether the gateway may already have accepted the request.</param>
        /// <param name="retrySafety">Whether repeating the request is known to be duplication-safe.</param>
        public SmsRequestTimeoutException(
            TimeSpan? timeout,
            Exception innerException,
            SmsFailureStage failureStage,
            bool requestMayHaveBeenAccepted,
            SmsRetrySafety retrySafety)
            : base(CreateMessage(timeout), innerException)
        {
            Timeout = timeout;
            FailureStage = failureStage;
            RequestMayHaveBeenAccepted = requestMayHaveBeenAccepted;
            RetrySafety = retrySafety;
        }

        /// <summary>Gets the effective timeout, when known.</summary>
        public TimeSpan? Timeout { get; }

        /// <summary>Gets the stage at which timeout occurred.</summary>
        public SmsFailureStage FailureStage { get; }

        /// <summary>Gets whether the gateway may already have accepted the request.</summary>
        public bool RequestMayHaveBeenAccepted { get; }

        /// <summary>Gets whether repeating the request is known to be duplication-safe.</summary>
        public SmsRetrySafety RetrySafety { get; }

        /// <summary>Gets whether repeating the request is known to be duplication-safe.</summary>
        public bool CanRetrySafely => RetrySafety == SmsRetrySafety.Safe;

        private static string CreateMessage(TimeSpan? timeout)
        {
            if (!timeout.HasValue || timeout.Value == System.Threading.Timeout.InfiniteTimeSpan)
            {
                return "The SMS gateway request was canceled by an HTTP timeout.";
            }

            return "The SMS gateway request exceeded the configured timeout of " +
                timeout.Value.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture) +
                " seconds.";
        }
    }
}
