using System;
using System.Threading;

namespace IranSMS.Infrastructure
{
    /// <summary>Controls bounded and cancellation-aware HTTP behavior used by SMS providers.</summary>
    public sealed class SmsHttpClientOptions
    {
        private const int DefaultMaxRequestContentBytes = 1024 * 1024;
        private const int DefaultMaxResponseContentBytes = 256 * 1024;

        /// <summary>Gets or sets the per-request timeout. Use <see cref="Timeout.InfiniteTimeSpan"/> to disable the package timeout.</summary>
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(20);

        /// <summary>Gets or sets the maximum serialized request size in bytes.</summary>
        public int MaxRequestContentBytes { get; set; } = DefaultMaxRequestContentBytes;

        /// <summary>Gets or sets the maximum decompressed response size in bytes.</summary>
        public int MaxResponseContentBytes { get; set; } = DefaultMaxResponseContentBytes;

        /// <summary>Gets or sets the maximum number of in-flight HTTP requests per provider instance.</summary>
        public int MaxConcurrentRequests { get; set; } = 16;

        /// <summary>Gets or sets whether gateway endpoints must use HTTPS.</summary>
        public bool RequireHttps { get; set; } = true;

        /// <summary>Validates the configured timeout, size limits, concurrency, and transport policy.</summary>
        /// <exception cref="ArgumentOutOfRangeException">A configured numeric limit is outside the supported range.</exception>
        public void Validate()
        {
            if (RequestTimeout != Timeout.InfiniteTimeSpan &&
                (RequestTimeout < TimeSpan.FromMilliseconds(1) || RequestTimeout > TimeSpan.FromMilliseconds(int.MaxValue)))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(RequestTimeout),
                    "Request timeout must be between 1 millisecond and Int32.MaxValue milliseconds, or Timeout.InfiniteTimeSpan.");
            }

            if (MaxRequestContentBytes < 1024 || MaxRequestContentBytes > 16 * 1024 * 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxRequestContentBytes), "Maximum request content must be between 1 KB and 16 MB.");
            }

            if (MaxResponseContentBytes < 1024 || MaxResponseContentBytes > 16 * 1024 * 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxResponseContentBytes), "Maximum response content must be between 1 KB and 16 MB.");
            }

            if (MaxConcurrentRequests < 1 || MaxConcurrentRequests > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxConcurrentRequests), "Maximum concurrent requests must be between 1 and 1024.");
            }

        }

        internal SmsHttpClientOptions CreateValidatedSnapshot()
        {
            Validate();
            return new SmsHttpClientOptions
            {
                RequestTimeout = RequestTimeout,
                MaxRequestContentBytes = MaxRequestContentBytes,
                MaxResponseContentBytes = MaxResponseContentBytes,
                MaxConcurrentRequests = MaxConcurrentRequests,
                RequireHttps = RequireHttps
            };
        }
    }
}
