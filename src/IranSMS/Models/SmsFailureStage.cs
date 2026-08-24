namespace IranSMS.Models
{
    /// <summary>Identifies the stage at which an SMS operation failed.</summary>
    public enum SmsFailureStage
    {
        /// <summary>The failure stage is not known.</summary>
        Unknown = 0,

        /// <summary>Local configuration or message validation failed before network activity.</summary>
        Validation = 1,

        /// <summary>The request payload could not be serialized before network activity.</summary>
        Serialization = 2,

        /// <summary>The operation failed before the HTTP request was handed to the transport.</summary>
        BeforeRequest = 3,

        /// <summary>The HTTP request was being connected or transmitted.</summary>
        SendingRequest = 4,

        /// <summary>The request was sent and the client was waiting for response headers.</summary>
        AwaitingResponse = 5,

        /// <summary>The client was reading the gateway response body.</summary>
        ReadingResponse = 6,

        /// <summary>The client received a response but could not parse or validate it.</summary>
        ParsingResponse = 7,

        /// <summary>The gateway returned a structured rejection.</summary>
        ProviderRejected = 8
    }
}
