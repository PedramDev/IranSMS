using System;
using System.Collections.Generic;
using IranSMS.Utilities;

namespace IranSMS.Models
{
    /// <summary>Represents a normal text message.</summary>
    public sealed class SmsTextMessage
    {
        /// <summary>Initializes a text message.</summary>
        /// <param name="recipients">The recipients to submit.</param>
        /// <param name="text">The SMS text.</param>
        public SmsTextMessage(IEnumerable<string> recipients, string text)
        {
            Recipients = RecipientSanitizer.Prepare(recipients);
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("SMS text is required.", nameof(text));
            }

            Text = text;
        }

        /// <summary>Gets the unique, sanitized recipients.</summary>
        public IReadOnlyList<string> Recipients { get; }

        /// <summary>Gets the SMS text.</summary>
        public string Text { get; }
    }
}
