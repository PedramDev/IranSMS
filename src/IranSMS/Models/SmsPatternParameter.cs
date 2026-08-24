using System;

namespace IranSMS.Models
{
    /// <summary>Represents one named pattern or template parameter.</summary>
    public sealed class SmsPatternParameter
    {
        private const int MaximumNameCharacters = 256;

        /// <summary>Initializes a pattern parameter.</summary>
        /// <param name="name">The provider parameter name.</param>
        /// <param name="value">The parameter value. A null value becomes an empty string.</param>
        public SmsPatternParameter(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Pattern parameter name is required.", nameof(name));
            }

            Name = name.Trim();
            if (Name.Length > MaximumNameCharacters)
            {
                throw new ArgumentException("Pattern parameter name cannot exceed 256 characters.", nameof(name));
            }

            Value = value ?? string.Empty;
        }

        /// <summary>Gets the provider parameter name.</summary>
        public string Name { get; }

        /// <summary>Gets the parameter value.</summary>
        public string Value { get; }
    }
}
