namespace IranSMS.Diagnostics
{
    /// <summary>Exposes stable diagnostic source names for tracing and metrics subscriptions.</summary>
    public static class SmsDiagnostics
    {
        /// <summary>The <c>ActivitySource</c> name emitted by the package.</summary>
        public const string ActivitySourceName = "IranSMS";

        /// <summary>The <c>Meter</c> name emitted by the package.</summary>
        public const string MeterName = "IranSMS";
    }
}
