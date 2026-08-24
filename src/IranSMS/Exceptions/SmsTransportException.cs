using System;
using IranSMS.Models;

namespace IranSMS.Exceptions
{
    /// <summary>Represents a network transport failure while contacting a gateway.</summary>
    public sealed class SmsTransportException : Exception
    {
        /// <summary>Initializes a transport exception with conservative retry metadata.</summary>
        /// <param name="message">A safe transport error message.</param>
        /// <param name="innerException">The underlying network exception.</param>
        public SmsTransportException(string message, Exception innerException)
            : this(
                message,
                innerException,
                SmsFailureStage.SendingRequest,
                requestMayHaveBeenAccepted: true,
                SmsRetrySafety.Unsafe)
        {
        }

        /// <summary>Initializes a transport exception.</summary>
        /// <param name="message">A safe transport error message.</param>
        /// <param name="innerException">The underlying network exception.</param>
        /// <param name="failureStage">The stage at which transport failed.</param>
        /// <param name="requestMayHaveBeenAccepted">Whether the gateway may already have accepted the request.</param>
        /// <param name="retrySafety">Whether repeating the request is known to be duplication-safe.</param>
        public SmsTransportException(
            string message,
            Exception innerException,
            SmsFailureStage failureStage,
            bool requestMayHaveBeenAccepted,
            SmsRetrySafety retrySafety)
            : base(message, innerException)
        {
            FailureStage = failureStage;
            RequestMayHaveBeenAccepted = requestMayHaveBeenAccepted;
            RetrySafety = retrySafety;
        }

        /// <summary>Gets the stage at which transport failed.</summary>
        public SmsFailureStage FailureStage { get; }

        /// <summary>Gets whether the gateway may already have accepted the request.</summary>
        public bool RequestMayHaveBeenAccepted { get; }

        /// <summary>Gets whether repeating the request is known to be duplication-safe.</summary>
        public SmsRetrySafety RetrySafety { get; }

        /// <summary>Gets whether repeating the request is known to be duplication-safe.</summary>
        public bool CanRetrySafely => RetrySafety == SmsRetrySafety.Safe;
    }
}
