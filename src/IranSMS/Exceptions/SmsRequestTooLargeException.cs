using System;

namespace IranSMS.Exceptions
{
    /// <summary>Represents an outgoing request that exceeded the configured safety limit.</summary>
    public sealed class SmsRequestTooLargeException : Exception
    {
        /// <summary>Initializes an oversized-request exception.</summary>
        /// <param name="maximumBytes">The configured request-size limit.</param>
        public SmsRequestTooLargeException(int maximumBytes)
            : base("The SMS gateway request content exceeded the configured limit of " + maximumBytes + " bytes.")
        {
            MaximumBytes = maximumBytes;
        }

        /// <summary>Gets the configured request-size limit.</summary>
        public int MaximumBytes { get; }
    }
}
