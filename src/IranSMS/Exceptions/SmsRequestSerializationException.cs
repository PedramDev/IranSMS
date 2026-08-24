using System;

namespace IranSMS.Exceptions
{
    /// <summary>Represents a request payload that could not be serialized for a gateway.</summary>
    public sealed class SmsRequestSerializationException : Exception
    {
        /// <summary>Initializes a request serialization exception.</summary>
        /// <param name="innerException">The underlying serialization failure.</param>
        public SmsRequestSerializationException(Exception innerException)
            : base("The SMS gateway request payload could not be serialized.", innerException)
        {
        }
    }
}
