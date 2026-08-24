namespace IranSMS.Utilities
{
    internal static class DiagnosticText
    {
        public const int MaximumProviderIdCharacters = 128;
        public const int MaximumProviderMessageCharacters = 4096;
        public const int MaximumFailureCodeCharacters = 512;
        public const int MaximumReferenceCharacters = 1024;
        public const int MaximumRecipientCharacters = 256;

        public static string? Limit(string? value, int maximumCharacters)
        {
            if (value == null || value.Length <= maximumCharacters)
            {
                return value;
            }

            return value.Substring(0, maximumCharacters);
        }
    }
}
