namespace IranSMS.Models
{
    /// <summary>Describes whether a gateway accepted an outbound submission.</summary>
    public enum SmsSubmissionStatus
    {
        /// <summary>The gateway outcome could not be determined.</summary>
        Unknown = 0,

        /// <summary>The gateway accepted every requested recipient.</summary>
        Accepted = 1,

        /// <summary>The gateway rejected every requested recipient.</summary>
        Rejected = 2,

        /// <summary>The gateway accepted only part of the requested recipients.</summary>
        PartiallyAccepted = 3
    }
}
