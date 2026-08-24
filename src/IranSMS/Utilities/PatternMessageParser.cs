using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using IranSMS.Models;

namespace IranSMS.Utilities
{
    /// <summary></summary>
    public static class PatternMessageParser
    {
        private static readonly char[] StandardKeyTrimCharacters = { '}', '{', '%', ' ', '\t' };
        private static readonly char[] MeliPayamakSectionSeparators = { '@' };
        private static readonly char[] MeliPayamakValueSeparators = { ';' };

        /// <summary>Attempts to parse standard, Kavenegar legacy, or MeliPayamak legacy pattern syntax.</summary>
        /// <param name="message">The legacy message value.</param>
        /// <param name="templateCode">The parsed template code, or <see langword="null"/>.</param>
        /// <param name="parameters">The parsed parameters. This collection is never null.</param>
        /// <returns><see langword="true"/> when a supported pattern syntax is detected.</returns>
        public static bool TryParse(
            string? message,
            out string? templateCode,
            out IReadOnlyList<SmsPatternParameter> parameters)
        {
            templateCode = null;
            parameters = Array.Empty<SmsPatternParameter>();
            if (message == null || message.Trim().Length == 0)
            {
                return false;
            }

            return TryParseStandard(message, out templateCode, out parameters) ||
                TryParseMeliPayamakLegacy(message, out templateCode, out parameters) ||
                TryParseKavenegarLegacy(message, out templateCode, out parameters);
        }

        private static bool TryParseStandard(
            string message,
            out string? templateCode,
            out IReadOnlyList<SmsPatternParameter> parameters)
        {
            templateCode = null;
            var result = new List<SmsPatternParameter>();
            string[] parts = Regex.Split(message.Replace("\\r\\n", "\n").Replace("\\n", "\n"), "\\r?\\n|~");
            foreach (string rawPart in parts)
            {
                string part = rawPart.Trim();
                int separator = part.IndexOf(':');
                if (separator <= 0)
                {
                    continue;
                }

                string key = part.Substring(0, separator).Trim(StandardKeyTrimCharacters);
                string value = part.Substring(separator + 1).Trim();
                if (key.Equals("pattern", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("pcode", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("patterncode", StringComparison.OrdinalIgnoreCase))
                {
                    templateCode = value;
                }
                else if (key.Length > 0)
                {
                    result.Add(new SmsPatternParameter(key, value));
                }
            }

            parameters = result.AsReadOnly();
            return !string.IsNullOrWhiteSpace(templateCode);
        }

        private static bool TryParseMeliPayamakLegacy(
            string message,
            out string? templateCode,
            out IReadOnlyList<SmsPatternParameter> parameters)
        {
            templateCode = null;
            var result = new List<SmsPatternParameter>();
            if (!message.StartsWith("@", StringComparison.Ordinal) || message.IndexOf("##", StringComparison.Ordinal) < 0)
            {
                parameters = result.AsReadOnly();
                return false;
            }

            string[] parts = message.Split(MeliPayamakSectionSeparators);
            if (parts.Length < 3)
            {
                parameters = result.AsReadOnly();
                return false;
            }

            templateCode = parts[1].Trim();
            string values = parts[2].Replace("##shared", string.Empty).Replace("##", string.Empty);
            int index = 0;
            foreach (string value in values.Split(MeliPayamakValueSeparators).Select(static item => item.Trim()).Where(static item => item.Length > 0))
            {
                result.Add(new SmsPatternParameter(index.ToString(CultureInfo.InvariantCulture), value));
                index++;
            }

            parameters = result.AsReadOnly();
            return !string.IsNullOrEmpty(templateCode);
        }

        private static bool TryParseKavenegarLegacy(
            string message,
            out string? templateCode,
            out IReadOnlyList<SmsPatternParameter> parameters)
        {
            templateCode = null;
            var result = new List<SmsPatternParameter>();
            if (message.IndexOf("template=", StringComparison.OrdinalIgnoreCase) < 0)
            {
                parameters = result.AsReadOnly();
                return false;
            }

            Match templateMatch = Regex.Match(
                message,
                @"template\s*=\s*(.*?)(?=(?:token(?:\d+)?\s*=)|[|&\r\n]|$)",
                RegexOptions.IgnoreCase);
            if (!templateMatch.Success)
            {
                parameters = result.AsReadOnly();
                return false;
            }

            templateCode = templateMatch.Groups[1].Value.Trim();
            foreach (Match tokenMatch in Regex.Matches(
                message,
                @"(token(?:\d+)?)\s*=\s*(.*?)(?=(?:token(?:\d+)?\s*=)|[|&\r\n]|$)",
                RegexOptions.IgnoreCase))
            {
                result.Add(new SmsPatternParameter(
                    tokenMatch.Groups[1].Value.ToLowerInvariant(),
                    tokenMatch.Groups[2].Value.Trim()));
            }

            parameters = result.AsReadOnly();
            return !string.IsNullOrEmpty(templateCode);
        }
    }
}
