using System.Threading;
using System.Threading.Tasks;
using IranSMS.Models;

namespace IranSMS.Abstractions
{
    /// <summary>Defines a gateway capable of submitting text or pattern messages.</summary>
    public interface ISmsProvider
    {
        /// <summary>Gets the stable provider identifier.</summary>
        string Id { get; }

        /// <summary>Gets the human-readable provider name.</summary>
        string DisplayName { get; }

        /// <summary>Gets whether the provider supports pattern or template messages.</summary>
        bool SupportsPattern { get; }

        /// <summary>Submits a normal text message.</summary>
        /// <param name="message">The message to submit.</param>
        /// <param name="cancellationToken">Cancels waiting and network I/O.</param>
        /// <returns>The gateway submission outcome.</returns>
        Task<SmsSendResult> SendTextAsync(
            SmsTextMessage message,
            CancellationToken cancellationToken = default);

        /// <summary>Submits a pattern or template message.</summary>
        /// <param name="message">The pattern message to submit.</param>
        /// <param name="cancellationToken">Cancels waiting and network I/O.</param>
        /// <returns>The gateway submission outcome.</returns>
        Task<SmsSendResult> SendPatternAsync(
            SmsPatternMessage message,
            CancellationToken cancellationToken = default);
    }
}
