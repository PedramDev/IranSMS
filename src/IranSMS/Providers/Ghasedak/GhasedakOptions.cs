namespace IranSMS.Providers.Ghasedak
{
    /// <summary>Configures the Ghasedak provider.</summary>
    public sealed class GhasedakOptions
    {
        /// <summary>Initializes Ghasedak options.</summary>
        public GhasedakOptions()
        {
        }

        internal GhasedakOptions(GhasedakOptions source)
        {
            ApiKey = source.ApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
            Agent = source.Agent;
        }

        /// <summary>Gets or sets the Ghasedak API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender number used for bulk SMS.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the Ghasedak API base URL.</summary>
        public string BaseUrl { get; set; } = "https://gateway.ghasedaksms.com/api/v1/";

        /// <summary>Gets or sets the non-secret client agent identifier.</summary>
        public string Agent { get; set; } = "IranSMS";
    }
}
