using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using IranSMS.Utilities;

namespace IranSMS.Models
{
    /// <summary>Represents a pattern or template message.</summary>
    public sealed class SmsPatternMessage
    {
        private const int MaximumPatternParameters = 1000;
        private const int MaximumTemplateCodeCharacters = 256;

        /// <summary>Initializes a pattern message.</summary>
        /// <param name="recipients">The recipients to submit.</param>
        /// <param name="templateCode">The provider template or pattern code.</param>
        /// <param name="parameters">The template parameters.</param>
        public SmsPatternMessage(
            IEnumerable<string> recipients,
            string templateCode,
            IEnumerable<SmsPatternParameter>? parameters)
        {
            Recipients = RecipientSanitizer.Prepare(recipients);
            if (string.IsNullOrWhiteSpace(templateCode))
            {
                throw new ArgumentException("Template code is required.", nameof(templateCode));
            }

            TemplateCode = templateCode.Trim();
            if (TemplateCode.Length > MaximumTemplateCodeCharacters)
            {
                throw new ArgumentException("Template code cannot exceed 256 characters.", nameof(templateCode));
            }

            var parameterList = new List<SmsPatternParameter>();
            if (parameters != null)
            {
                foreach (SmsPatternParameter? parameter in parameters)
                {
                    if (parameter == null)
                    {
                        throw new ArgumentException("Pattern parameters cannot contain null values.", nameof(parameters));
                    }

                    parameterList.Add(parameter);
                    if (parameterList.Count > MaximumPatternParameters)
                    {
                        throw new ArgumentException("A pattern message cannot contain more than 1000 parameters.", nameof(parameters));
                    }
                }
            }

            Parameters = new ReadOnlyCollection<SmsPatternParameter>(parameterList);
        }

        /// <summary>Gets the unique, sanitized recipients.</summary>
        public IReadOnlyList<string> Recipients { get; }

        /// <summary>Gets the provider template or pattern code.</summary>
        public string TemplateCode { get; }

        /// <summary>Gets the template parameters.</summary>
        public IReadOnlyList<SmsPatternParameter> Parameters { get; }
    }
}
