namespace IranSMS.Providers.IpPanel
{
    /// <summary>Configures the IPPanel provider.</summary>
    public sealed class IpPanelOptions
    {
        /// <summary>Initializes IPPanel options.</summary>
        public IpPanelOptions()
        {
        }

        internal IpPanelOptions(IpPanelOptions source)
        {
            ApiKey = source.ApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
        }

        /// <summary>Gets or sets the IPPanel API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender number.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the IPPanel API base URL.</summary>
        public string BaseUrl { get; set; } = "https://edge.ippanel.com/v1/";
    }
}
