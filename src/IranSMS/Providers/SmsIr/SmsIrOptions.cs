namespace IranSMS.Providers.SmsIr
{
    /// <summary>Configures the SMS.ir provider.</summary>
    public sealed class SmsIrOptions
    {
        /// <summary>Initializes SMS.ir options.</summary>
        public SmsIrOptions()
        {
        }

        internal SmsIrOptions(SmsIrOptions source)
        {
            ApiKey = source.ApiKey;
            LineNumber = source.LineNumber;
            BaseUrl = source.BaseUrl;
            BulkBatchSize = source.BulkBatchSize;
        }

        /// <summary>Gets or sets the SMS.ir API key.</summary>
        public string ApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the line number used for bulk SMS.</summary>
        public string LineNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the SMS.ir API base URL.</summary>
        public string BaseUrl { get; set; } = "https://api.sms.ir/v1/";

        /// <summary>Gets or sets the recipient count per bulk request. The value must be between 1 and 100.</summary>
        public int BulkBatchSize { get; set; } = 100;
    }
}
