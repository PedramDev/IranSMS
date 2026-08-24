using System;

namespace IranSMS.Exceptions
{
    /// <summary>Represents a response that exceeded the configured memory-safety limit.</summary>
    public sealed class SmsResponseTooLargeException : Exception
    {
        /// <summary>Initializes an oversized-response exception.</summary>
        /// <param name="maximumBytes">The configured response-size limit.</param>
        public SmsResponseTooLargeException(int maximumBytes)
            : base("The SMS gateway response exceeded the configured limit of " + maximumBytes + " bytes.")
        {
            MaximumBytes = maximumBytes;
        }

        /// <summary>Gets the configured response-size limit.</summary>
        public int MaximumBytes { get; }
    }
}
