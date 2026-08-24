using System;
using System.Text;

namespace IranSMS.Utilities
{
    /// <summary>Normalizes Iranian mobile numbers without performing network validation.</summary>
    public static class IranianPhoneNumber
    {
        /// <summary>Attempts to normalize a value to the local <c>09xxxxxxxxx</c> format.</summary>
        /// <param name="value">The input number.</param>
        /// <param name="normalized">The normalized number when successful; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the value is a structurally valid Iranian mobile number.</returns>
        public static bool TryNormalizeLocal(string? value, out string? normalized)
        {
            normalized = null;
            string compact = Compact(value);
            if (compact.Length == 0)
            {
                return false;
            }

            if (compact.StartsWith("+98", StringComparison.Ordinal))
            {
                compact = "0" + compact.Substring(3);
            }
            else if (compact.StartsWith("0098", StringComparison.Ordinal))
            {
                compact = "0" + compact.Substring(4);
            }
            else if (compact.StartsWith("98", StringComparison.Ordinal) && compact.Length == 12)
            {
                compact = "0" + compact.Substring(2);
            }
            else if (compact.StartsWith("9", StringComparison.Ordinal) && compact.Length == 10)
            {
                compact = "0" + compact;
            }

            if (compact.Length != 11 || !compact.StartsWith("09", StringComparison.Ordinal))
            {
                return false;
            }

            for (int index = 0; index < compact.Length; index++)
            {
                if (compact[index] < '0' || compact[index] > '9')
                {
                    return false;
                }
            }

            normalized = compact;
            return true;
        }

        /// <summary>Attempts to normalize a value to the international <c>+989xxxxxxxxx</c> format.</summary>
        /// <param name="value">The input number.</param>
        /// <param name="normalized">The normalized number when successful; otherwise <see langword="null"/>.</param>
        /// <returns><see langword="true"/> when the value is a structurally valid Iranian mobile number.</returns>
        public static bool TryNormalizeInternational(string? value, out string? normalized)
        {
            normalized = null;
            string? local;
            if (!TryNormalizeLocal(value, out local) || local == null)
            {
                return false;
            }

            normalized = "+98" + local.Substring(1);
            return true;
        }

        /// <summary>Returns a local normalized number when possible, otherwise the trimmed original value.</summary>
        public static string NormalizeLocalOrOriginal(string? value)
        {
            string? normalized;
            return TryNormalizeLocal(value, out normalized) && normalized != null
                ? normalized
                : (value ?? string.Empty).Trim();
        }

        /// <summary>Returns an international normalized number when possible, otherwise the trimmed original value.</summary>
        public static string NormalizeInternationalOrOriginal(string? value)
        {
            string? normalized;
            return TryNormalizeInternational(value, out normalized) && normalized != null
                ? normalized
                : (value ?? string.Empty).Trim();
        }

        private static string Compact(string? value)
        {
            string english = PersianDigitConverter.ToEnglish(value) ?? string.Empty;
            english = english.Trim();
            var builder = new StringBuilder(english.Length);
            foreach (char character in english)
            {
                if (char.IsWhiteSpace(character) || character == '-' || character == '(' || character == ')')
                {
                    continue;
                }

                builder.Append(character);
            }

            return builder.ToString();
        }
    }
}
