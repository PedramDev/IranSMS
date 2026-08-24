namespace IranSMS.Providers.MeliPayamak
{
    /// <summary>Configures the MeliPayamak provider.</summary>
    public sealed class MeliPayamakOptions
    {
        /// <summary>Initializes MeliPayamak options.</summary>
        public MeliPayamakOptions()
        {
        }

        internal MeliPayamakOptions(MeliPayamakOptions source)
        {
            Username = source.Username;
            PasswordOrApiKey = source.PasswordOrApiKey;
            SenderNumber = source.SenderNumber;
            BaseUrl = source.BaseUrl;
        }

        /// <summary>Gets or sets the account username.</summary>
        public string Username { get; set; } = string.Empty;

        /// <summary>Gets or sets the account password or API key.</summary>
        public string PasswordOrApiKey { get; set; } = string.Empty;

        /// <summary>Gets or sets the sender number used for normal SMS.</summary>
        public string SenderNumber { get; set; } = string.Empty;

        /// <summary>Gets or sets the MeliPayamak API base URL.</summary>
        public string BaseUrl { get; set; } = "https://rest.payamak-panel.com/api/SendSMS/";
    }
}
