namespace IranSMS.Providers.FarazSms
{
    /// <summary>Configures the FarazSms provider.</summary>
    public sealed class FarazSmsOptions
    {
        /// <summary>Initializes FarazSms options.</summary>
        public FarazSmsOptions()
        {
        }

        internal FarazSmsOptions(FarazSmsOptions source)
        {
            ApiKey = source.ApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
            NumberFormat = source.NumberFormat;
        }

        /// <summary>Gets or sets the FarazSms API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender number.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the FarazSms API base URL.</summary>
        public string BaseUrl { get; set; } = "https://api.iranpayamak.com/";

        /// <summary>
        /// `english` / `persian`
        /// </summary>
        public FarazSmsNumberFormat NumberFormat { get; set; } = FarazSmsNumberFormat.English;
    }

    /// <summary>
    /// 
    /// </summary>
    public enum FarazSmsNumberFormat
    {
        /// <summary>
        /// persian
        /// </summary>
        Persian,

        /// <summary>
        /// English
        /// </summary>
        English
    }
}
