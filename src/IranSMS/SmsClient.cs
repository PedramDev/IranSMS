using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Utilities;

namespace IranSMS
{
    /// <summary>Provides a provider-neutral entry point for SMS submission.</summary>
    public sealed class SmsClient
    {
        /// <summary>Initializes a client for one provider instance.</summary>
        /// <param name="provider">The provider used for all submissions.</param>
        public SmsClient(ISmsProvider provider)
        {
            Provider = provider ?? throw new ArgumentNullException(nameof(provider));
        }

        /// <summary>Gets the provider used by this client.</summary>
        public ISmsProvider Provider { get; }

        /// <summary>Submits a normal text message.</summary>
        public Task<SmsSendResult> SendTextAsync(
            IEnumerable<string> recipients,
            string text,
            CancellationToken cancellationToken = default)
        {
            return Provider.SendTextAsync(new SmsTextMessage(recipients, text), cancellationToken);
        }

        /// <summary>Submits a pattern or template message.</summary>
        public Task<SmsSendResult> SendPatternAsync(
            IEnumerable<string> recipients,
            string templateCode,
            IEnumerable<SmsPatternParameter>? parameters,
            CancellationToken cancellationToken = default)
        {
            return Provider.SendPatternAsync(
                new SmsPatternMessage(recipients, templateCode, parameters),
                cancellationToken);
        }

        /// <summary>Parses a legacy pattern value when possible; otherwise submits it as normal text.</summary>
        public Task<SmsSendResult> SendLegacyMessageAsync(
            IEnumerable<string> recipients,
            string message,
            CancellationToken cancellationToken = default)
        {
            string? templateCode;
            IReadOnlyList<SmsPatternParameter> parameters;
            if (PatternMessageParser.TryParse(message, out templateCode, out parameters) && templateCode != null)
            {
                return SendPatternAsync(recipients, templateCode, parameters, cancellationToken);
            }

            return SendTextAsync(recipients, message, cancellationToken);
        }
    }
}
