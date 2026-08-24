namespace IranSMS.Providers.Bale
{
    /// <summary>Configures the Bale messenger provider.</summary>
    public sealed class BaleOptions
    {
        /// <summary>Initializes Bale options.</summary>
        public BaleOptions()
        {
        }

        internal BaleOptions(BaleOptions source)
        {
            ApiKey = source.ApiKey;
            BotId = source.BotId;
            Endpoint = source.Endpoint;
        }

        /// <summary>Gets or sets the Bale API access key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the Bale bot identifier.</summary>
        public long BotId { get; set; }

        /// <summary>Gets or sets the Bale send-message endpoint.</summary>
        public string Endpoint { get; set; } = "https://safir.bale.ai/api/v3/send_message";
    }
}
