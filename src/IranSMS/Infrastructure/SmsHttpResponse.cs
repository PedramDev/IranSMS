using System;
using System.Net;
using Newtonsoft.Json.Linq;
using IranSMS.Utilities;

namespace IranSMS.Infrastructure
{
    /// <summary>Represents a bounded HTTP response returned by an SMS gateway.</summary>
    public sealed class SmsHttpResponse
    {
        /// <summary>Initializes a bounded gateway response.</summary>
        /// <param name="statusCode">The HTTP status code.</param>
        /// <param name="body">The bounded response body.</param>
        /// <param name="json">The parsed JSON value, when valid JSON was returned.</param>
        /// <param name="retryAfter">The delay requested by the gateway before retrying.</param>
        /// <param name="providerRequestId">A gateway request or correlation identifier.</param>
        public SmsHttpResponse(
            HttpStatusCode statusCode,
            string body,
            JToken? json,
            TimeSpan? retryAfter = null,
            string? providerRequestId = null)
        {
            StatusCode = statusCode;
            Body = body ?? string.Empty;
            BodyPreview = DiagnosticText.Limit(Body, DiagnosticText.MaximumProviderMessageCharacters) ?? string.Empty;
            Json = json;
            RetryAfter = retryAfter;
            ProviderRequestId = DiagnosticText.Limit(providerRequestId, DiagnosticText.MaximumReferenceCharacters);
        }

        /// <summary>Gets the HTTP status code.</summary>
        public HttpStatusCode StatusCode { get; }

        /// <summary>Gets the numeric HTTP status code.</summary>
        public int StatusCodeNumber => (int)StatusCode;

        /// <summary>Gets the bounded response body.</summary>
        public string Body { get; }

        /// <summary>Gets a bounded body preview. It may contain provider data and must not be logged without host-side redaction.</summary>
        public string BodyPreview { get; }

        /// <summary>Gets the parsed JSON value, when valid JSON was returned.</summary>
        public JToken? Json { get; }

        /// <summary>Gets the gateway-requested delay before retrying.</summary>
        public TimeSpan? RetryAfter { get; }

        /// <summary>Gets a gateway request or correlation identifier.</summary>
        public string? ProviderRequestId { get; }

        /// <summary>Gets whether the HTTP status code is in the successful range.</summary>
        public bool IsSuccessStatusCode => StatusCodeNumber >= 200 && StatusCodeNumber <= 299;
    }
}
