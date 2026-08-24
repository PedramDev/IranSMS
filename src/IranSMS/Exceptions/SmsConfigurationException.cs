using System;

namespace IranSMS.Exceptions
{
    /// <summary>Represents missing or invalid gateway configuration.</summary>
    public sealed class SmsConfigurationException : Exception
    {
        /// <summary>Initializes a configuration exception.</summary>
        /// <param name="message">A safe configuration error message.</param>
        public SmsConfigurationException(string message)
            : base(message)
        {
        }
    }
}
