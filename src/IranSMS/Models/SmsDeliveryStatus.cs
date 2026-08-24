namespace IranSMS.Models
{
    /// <summary>Describes a delivery state reported by a gateway after submission.</summary>
    public enum SmsDeliveryStatus
    {
        /// <summary>No delivery information is available.</summary>
        Unknown = 0,

        /// <summary>The gateway queued the message.</summary>
        Queued = 1,

        /// <summary>The gateway sent the message toward the operator.</summary>
        Sent = 2,

        /// <summary>The destination operator reported delivery.</summary>
        Delivered = 3,

        /// <summary>The gateway or operator reported failure.</summary>
        Failed = 4,

        /// <summary>The message expired before delivery.</summary>
        Expired = 5
    }
}
