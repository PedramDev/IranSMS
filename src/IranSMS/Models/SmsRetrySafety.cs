namespace IranSMS.Models
{
    /// <summary>Describes whether repeating a failed submission is known to be safe.</summary>
    public enum SmsRetrySafety
    {
        /// <summary>The library cannot determine whether retrying would duplicate the message.</summary>
        Unknown = 0,

        /// <summary>The request is known not to have been accepted, so retrying is safe.</summary>
        Safe = 1,

        /// <summary>The request may have been accepted, so automatic retry can duplicate the message.</summary>
        Unsafe = 2
    }
}
