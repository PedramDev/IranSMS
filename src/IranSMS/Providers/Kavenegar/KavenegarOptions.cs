namespace IranSMS.Providers.Kavenegar
{
    /// <summary>Configures the Kavenegar provider.</summary>
    public sealed class KavenegarOptions
    {
        /// <summary>Initializes Kavenegar options.</summary>
        public KavenegarOptions()
        {
        }

        internal KavenegarOptions(KavenegarOptions source)
        {
            ApiKey = source.ApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
        }

        /// <summary>Gets or sets the Kavenegar API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender number used for normal SMS.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the Kavenegar API base URL.</summary>
        public string BaseUrl { get; set; } = "https://api.kavenegar.com/v1/";
    }
}
