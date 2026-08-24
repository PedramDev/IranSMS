using System.Text;

namespace IranSMS.Utilities
{
    /// <summary>Converts Persian and Arabic-Indic digits to ASCII digits.</summary>
    public static class PersianDigitConverter
    {
        private const string PersianDigits = "۰۱۲۳۴۵۶۷۸۹";
        private const string ArabicDigits = "٠١٢٣٤٥٦٧٨٩";

        /// <summary>Converts digits while preserving all non-digit characters.</summary>
        /// <param name="value">The input text.</param>
        /// <returns>The converted text, or <see langword="null"/> when the input is null.</returns>
        public static string? ToEnglish(string? value)
        {
            if (value is null)
            {
                return null;
            }

            if (value.Length == 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            foreach (char character in value)
            {
                int index = PersianDigits.IndexOf(character);
                if (index < 0)
                {
                    index = ArabicDigits.IndexOf(character);
                }

                builder.Append(index >= 0 ? (char)('0' + index) : character);
            }

            return builder.ToString();
        }
    }
}
