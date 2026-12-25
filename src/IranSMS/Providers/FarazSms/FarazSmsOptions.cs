namespace IranSMS.Providers.FarazSms
{
    /// <summary>Configures the Faraz SMS provider.</summary>
    public sealed class FarazSmsOptions
    {
        /// <summary>Initializes Faraz SMS options.</summary>
        public FarazSmsOptions()
        {
        }

        internal FarazSmsOptions(FarazSmsOptions source)
        {
            ApiKey = source.ApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
        }

        /// <summary>Gets or sets the Faraz SMS API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender line number used for simple and pattern SMS.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the Faraz SMS API base URL.</summary>
        public string BaseUrl { get; set; } = "https://api.farazsms.com/";
    }
}
