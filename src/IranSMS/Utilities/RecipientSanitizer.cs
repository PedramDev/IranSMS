using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace IranSMS.Utilities
{
    internal static class RecipientSanitizer
    {
        private const int MaximumRecipientCharacters = 256;
        private const int MaximumRecipientsPerMessage = 10000;

        public static IReadOnlyList<string> Prepare(IEnumerable<string> recipients)
        {
            if (recipients == null)
            {
                throw new ArgumentNullException(nameof(recipients));
            }

            var unique = new HashSet<string>(StringComparer.Ordinal);
            var values = new List<string>();
            foreach (string? recipient in recipients)
            {
                string rawValue = recipient ?? string.Empty;
                if (rawValue.Length > MaximumRecipientCharacters)
                {
                    throw new ArgumentException("A recipient value cannot exceed 256 characters.", nameof(recipients));
                }

                string value = (PersianDigitConverter.ToEnglish(rawValue) ?? string.Empty).Trim();
                if (value.Length == 0)
                {
                    continue;
                }

                if (!unique.Add(value))
                {
                    continue;
                }

                values.Add(value);
                if (values.Count > MaximumRecipientsPerMessage)
                {
                    throw new ArgumentException("A single SMS operation cannot contain more than 10000 unique recipients.", nameof(recipients));
                }
            }

            if (values.Count == 0)
            {
                throw new ArgumentException("At least one recipient is required.", nameof(recipients));
            }

            return new ReadOnlyCollection<string>(values);
        }
    }
}
