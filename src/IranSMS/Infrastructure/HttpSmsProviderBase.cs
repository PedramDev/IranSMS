using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using IranSMS.Models;
using IranSMS.Exceptions;
using IranSMS.Diagnostics;

namespace IranSMS.Infrastructure
{
    /// <summary>Provides bounded, cancellation-aware HTTP primitives for gateway implementations.</summary>
    public abstract class HttpSmsProviderBase : IDisposable
    {
        private static readonly string[] ProviderRequestIdHeaderNames =
        {
            "x-request-id",
            "request-id",
            "x-correlation-id",
            "trace-id"
        };
        private const int StreamBufferSize = 8192;
        private const int FormEncodingCharacterBufferSize = 1024;
        private const int MaximumFormFields = 10000;
        private static readonly byte[] UpperHex = Encoding.ASCII.GetBytes("0123456789ABCDEF");
        private static readonly char[] CharsetTrimCharacters = { '"', '\'' };
        private static readonly Lazy<HttpClient> SharedHttpClient = new Lazy<HttpClient>(
            CreateSharedClient,
            LazyThreadSafetyMode.ExecutionAndPublication);

        private readonly string _telemetryProviderId;
        private readonly SmsHttpClientOptions _httpOptions;
        [SuppressMessage("Usage", "CA2213:Disposable fields should be disposed", Justification = "Disposing SemaphoreSlim while requests are completing can race with Release; it owns no wait handle unless AvailableWaitHandle is requested, which this type never does.")]
        private readonly SemaphoreSlim _requestGate;
        private int _disposed;

        /// <summary>Initializes a provider HTTP base.</summary>
        /// <param name="telemetryProviderId">A stable non-secret provider identifier used in diagnostics.</param>
        /// <param name="httpClient">A reusable client owned by the caller, or <see langword="null"/> to use the shared client.</param>
        /// <param name="httpOptions">Bounded transport options.</param>
        protected HttpSmsProviderBase(
            string telemetryProviderId,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            if (string.IsNullOrWhiteSpace(telemetryProviderId))
            {
                throw new ArgumentException("A telemetry provider id is required.", nameof(telemetryProviderId));
            }

            _telemetryProviderId = telemetryProviderId.Trim();
            _httpOptions = (httpOptions ?? new SmsHttpClientOptions()).CreateValidatedSnapshot();
            _requestGate = new SemaphoreSlim(_httpOptions.MaxConcurrentRequests, _httpOptions.MaxConcurrentRequests);
            HttpClient = httpClient ?? SharedHttpClient.Value;
        }

        /// <summary>Gets the reusable HTTP client. An injected client remains owned by the caller.</summary>
        protected HttpClient HttpClient { get; }

        /// <summary>Sends a bounded JSON POST request.</summary>
        protected Task<SmsHttpResponse> PostJsonAsync(
            string url,
            object? payload,
            IDictionary<string, string>? headers,
            CancellationToken cancellationToken)
        {
            return PostJsonAsync(url, payload, headers, "send", cancellationToken);
        }

        /// <summary>Sends a bounded JSON POST request with a non-secret diagnostic operation name.</summary>
        protected async Task<SmsHttpResponse> PostJsonAsync(
            string url,
            object? payload,
            IDictionary<string, string>? headers,
            string operation,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            await _requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                using (ByteArrayContent content = CreateBoundedJsonContentOrThrow(payload))
                using (var request = new HttpRequestMessage(HttpMethod.Post, CreateAbsoluteHttpUri(url)))
                {
                    request.Content = content;
                    AddHeaders(request, headers);
                    return await SendAsync(request, operation, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _requestGate.Release();
            }
        }

        /// <summary>Sends a bounded form-urlencoded POST request.</summary>
        protected Task<SmsHttpResponse> PostFormAsync(
            string url,
            IEnumerable<KeyValuePair<string, string>> values,
            IDictionary<string, string>? headers,
            CancellationToken cancellationToken)
        {
            return PostFormAsync(url, values, headers, "send", cancellationToken);
        }

        /// <summary>Sends a bounded form-urlencoded POST request with a non-secret diagnostic operation name.</summary>
        protected async Task<SmsHttpResponse> PostFormAsync(
            string url,
            IEnumerable<KeyValuePair<string, string>> values,
            IDictionary<string, string>? headers,
            string operation,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();
            await _requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                ThrowIfDisposed();
                using (ByteArrayContent content = CreateBoundedFormContent(values, cancellationToken))
                using (var request = new HttpRequestMessage(HttpMethod.Post, CreateAbsoluteHttpUri(url)))
                {
                    request.Content = content;
                    AddHeaders(request, headers);
                    return await SendAsync(request, operation, cancellationToken).ConfigureAwait(false);
                }
            }
            finally
            {
                _requestGate.Release();
            }
        }

        /// <summary>Prevents new requests without disposing an injected or shared HTTP client.</summary>
        /// <remarks>Requests that already passed the disposal check are allowed to complete.</remarks>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                GC.SuppressFinalize(this);
            }
        }

        private ByteArrayContent CreateBoundedJsonContentOrThrow(object? payload)
        {
            try
            {
                return CreateBoundedJsonContent(payload);
            }
            catch (SmsRequestTooLargeException)
            {
                throw;
            }
            catch (JsonException exception)
            {
                throw new SmsRequestSerializationException(exception);
            }
        }

        private ByteArrayContent CreateBoundedJsonContent(object? payload)
        {
            int initialCapacity = Math.Min(4096, _httpOptions.MaxRequestContentBytes);
            using (var memory = new MemoryStream(initialCapacity))
            {
                using (var boundedStream = new BoundedWriteStream(memory, _httpOptions.MaxRequestContentBytes, true))
                using (var textWriter = new StreamWriter(boundedStream, new UTF8Encoding(false), 1024, true))
                using (var jsonWriter = new JsonTextWriter(textWriter))
                {
                    CreateRequestSerializer().Serialize(jsonWriter, payload);
                    jsonWriter.Flush();
                    textWriter.Flush();
                }

                var content = new ByteArrayContent(memory.GetBuffer(), 0, checked((int)memory.Length));
                content.Headers.ContentType = new MediaTypeHeaderValue("application/json")
                {
                    CharSet = "utf-8"
                };
                return content;
            }
        }

        private static JsonSerializer CreateRequestSerializer()
        {
            return JsonSerializer.Create(new JsonSerializerSettings
            {
                Culture = CultureInfo.InvariantCulture,
                DateFormatHandling = DateFormatHandling.IsoDateFormat,
                DateTimeZoneHandling = DateTimeZoneHandling.RoundtripKind,
                Formatting = Formatting.None,
                MaxDepth = 64,
                ReferenceLoopHandling = ReferenceLoopHandling.Error,
                StringEscapeHandling = StringEscapeHandling.Default,
                TypeNameHandling = TypeNameHandling.None
            });
        }

        private ByteArrayContent CreateBoundedFormContent(
            IEnumerable<KeyValuePair<string, string>> values,
            CancellationToken cancellationToken)
        {
            if (values == null)
            {
                throw new ArgumentNullException(nameof(values));
            }

            int initialCapacity = Math.Min(4096, _httpOptions.MaxRequestContentBytes);
            using (var memory = new MemoryStream(initialCapacity))
            {
                using (var boundedStream = new BoundedWriteStream(memory, _httpOptions.MaxRequestContentBytes, true))
                {
                    var characterBuffer = new char[FormEncodingCharacterBufferSize];
                    var byteBuffer = new byte[FormEncodingCharacterBufferSize * 4];
                    bool first = true;
                    int fieldCount = 0;
                    foreach (KeyValuePair<string, string> value in values)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        fieldCount++;
                        if (fieldCount > MaximumFormFields)
                        {
                            throw new SmsRequestSerializationException(
                                new InvalidOperationException("The form payload contains too many fields."));
                        }

                        if (!first)
                        {
                            boundedStream.WriteByte((byte)'&');
                        }

                        WriteFormComponent(boundedStream, value.Key ?? string.Empty, characterBuffer, byteBuffer, cancellationToken);
                        boundedStream.WriteByte((byte)'=');
                        WriteFormComponent(boundedStream, value.Value ?? string.Empty, characterBuffer, byteBuffer, cancellationToken);
                        first = false;
                    }
                }

                var content = new ByteArrayContent(memory.GetBuffer(), 0, checked((int)memory.Length));
                content.Headers.ContentType = new MediaTypeHeaderValue("application/x-www-form-urlencoded");
                return content;
            }
        }

        private static void WriteFormComponent(
            Stream destination,
            string value,
            char[] characterBuffer,
            byte[] byteBuffer,
            CancellationToken cancellationToken)
        {
            if (value.Length == 0)
            {
                return;
            }

            int sourceOffset = 0;
            while (sourceOffset < value.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int charactersToCopy = Math.Min(characterBuffer.Length, value.Length - sourceOffset);
                if (sourceOffset + charactersToCopy < value.Length && char.IsHighSurrogate(value[sourceOffset + charactersToCopy - 1]))
                {
                    charactersToCopy--;
                }

                value.CopyTo(sourceOffset, characterBuffer, 0, charactersToCopy);
                int bytesUsed = Encoding.UTF8.GetBytes(characterBuffer, 0, charactersToCopy, byteBuffer, 0);
                for (int index = 0; index < bytesUsed; index++)
                {
                    byte current = byteBuffer[index];
                    if (IsFormUnreserved(current))
                    {
                        destination.WriteByte(current);
                    }
                    else if (current == 0x20)
                    {
                        destination.WriteByte((byte)'+');
                    }
                    else
                    {
                        destination.WriteByte((byte)'%');
                        destination.WriteByte(UpperHex[current >> 4]);
                        destination.WriteByte(UpperHex[current & 0x0F]);
                    }
                }

                sourceOffset += charactersToCopy;
            }
        }

        private static bool IsFormUnreserved(byte value)
        {
            return (value >= (byte)'a' && value <= (byte)'z') ||
                (value >= (byte)'A' && value <= (byte)'Z') ||
                (value >= (byte)'0' && value <= (byte)'9') ||
                value == (byte)'-' || value == (byte)'_' || value == (byte)'.' || value == (byte)'~';
        }

        private async Task<SmsHttpResponse> SendAsync(
            HttpRequestMessage request,
            string operation,
            CancellationToken callerCancellationToken)
        {
            callerCancellationToken.ThrowIfCancellationRequested();
            EnsureRequestSize(request.Content?.Headers.ContentLength);

            CancellationTokenSource? timeoutSource = null;
            CancellationToken effectiveCancellationToken = callerCancellationToken;
            if (_httpOptions.RequestTimeout != Timeout.InfiniteTimeSpan)
            {
                timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(callerCancellationToken);
                timeoutSource.CancelAfter(_httpOptions.RequestTimeout);
                effectiveCancellationToken = timeoutSource.Token;
            }

            string safeOperation = string.IsNullOrWhiteSpace(operation) ? "send" : operation.Trim();
            Activity? activity = SmsTelemetry.StartRequest(_telemetryProviderId, safeOperation);
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
#if NET462
                ConfigureLegacyServicePoint(request.RequestUri!);
#endif
                using (HttpResponseMessage response = await HttpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    effectiveCancellationToken).ConfigureAwait(false))
                {
                    string body = await ReadBoundedContentAsync(response.Content, effectiveCancellationToken).ConfigureAwait(false);
                    JToken? json = TryParseJson(body);
                    TimeSpan? retryAfter = GetRetryAfter(response.Headers);
                    string? providerRequestId = GetProviderRequestId(response.Headers);
                    stopwatch.Stop();
                    SmsTelemetry.RecordResponse(activity, _telemetryProviderId, safeOperation, response.StatusCode, stopwatch.Elapsed);
                    activity = null;
                    return new SmsHttpResponse(response.StatusCode, body, json, retryAfter, providerRequestId);
                }
            }
            catch (OperationCanceledException exception) when (!callerCancellationToken.IsCancellationRequested)
            {
                stopwatch.Stop();
                SmsTelemetry.RecordException(activity, _telemetryProviderId, safeOperation, exception, stopwatch.Elapsed, true);
                activity = null;
                throw new SmsRequestTimeoutException(
                    GetEffectiveTimeout(),
                    exception,
                    SmsFailureStage.AwaitingResponse,
                    requestMayHaveBeenAccepted: true,
                    SmsRetrySafety.Unsafe);
            }
            catch (OperationCanceledException) when (callerCancellationToken.IsCancellationRequested)
            {
                stopwatch.Stop();
                SmsTelemetry.RecordCancellation(activity, _telemetryProviderId, safeOperation, stopwatch.Elapsed);
                activity = null;
                throw;
            }
            catch (HttpRequestException exception)
            {
                stopwatch.Stop();
                SmsTelemetry.RecordException(activity, _telemetryProviderId, safeOperation, exception, stopwatch.Elapsed, false);
                activity = null;
                throw new SmsTransportException(
                    "The SMS gateway HTTP request failed.",
                    exception,
                    SmsFailureStage.SendingRequest,
                    requestMayHaveBeenAccepted: true,
                    SmsRetrySafety.Unsafe);
            }
            catch (IOException exception)
            {
                stopwatch.Stop();
                SmsTelemetry.RecordException(activity, _telemetryProviderId, safeOperation, exception, stopwatch.Elapsed, false);
                activity = null;
                throw new SmsTransportException(
                    "The SMS gateway response stream failed.",
                    exception,
                    SmsFailureStage.ReadingResponse,
                    requestMayHaveBeenAccepted: true,
                    SmsRetrySafety.Unsafe);
            }
            catch (Exception exception) when (!IsFatalException(exception))
            {
                stopwatch.Stop();
                SmsTelemetry.RecordException(activity, _telemetryProviderId, safeOperation, exception, stopwatch.Elapsed, false);
                activity = null;
                throw;
            }
            finally
            {
                activity?.Dispose();
                timeoutSource?.Dispose();
            }
        }

        private async Task<string> ReadBoundedContentAsync(HttpContent? content, CancellationToken cancellationToken)
        {
            if (content == null)
            {
                return string.Empty;
            }

            long? declaredLength = content.Headers.ContentLength;
            if (declaredLength.HasValue && declaredLength.Value > _httpOptions.MaxResponseContentBytes)
            {
                throw new SmsResponseTooLargeException(_httpOptions.MaxResponseContentBytes);
            }

            int initialCapacity = declaredLength.HasValue
                ? (int)Math.Min(declaredLength.Value, _httpOptions.MaxResponseContentBytes)
                : Math.Min(4096, _httpOptions.MaxResponseContentBytes);

#if NET8_0_OR_GREATER
            using (Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false))
#else
            using (Stream stream = await content.ReadAsStreamAsync().ConfigureAwait(false))
#endif
            using (var memory = new MemoryStream(initialCapacity))
            {
                var buffer = new byte[StreamBufferSize];
                int totalBytes = 0;
                while (true)
                {
#if NET8_0_OR_GREATER
                    int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
#else
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false);
#endif
                    if (bytesRead == 0)
                    {
                        break;
                    }

                    if (totalBytes > _httpOptions.MaxResponseContentBytes - bytesRead)
                    {
                        throw new SmsResponseTooLargeException(_httpOptions.MaxResponseContentBytes);
                    }

                    memory.Write(buffer, 0, bytesRead);
                    totalBytes += bytesRead;
                }

                Encoding encoding = ResolveEncoding(content);
                return encoding.GetString(memory.GetBuffer(), 0, totalBytes);
            }
        }

        private static JToken? TryParseJson(string body)
        {
            if (string.IsNullOrWhiteSpace(body))
            {
                return null;
            }

            try
            {
                using (var stringReader = new StringReader(body.TrimStart('\uFEFF')))
                using (var jsonReader = new JsonTextReader(stringReader)
                {
                    CloseInput = true,
                    DateParseHandling = DateParseHandling.None,
                    MaxDepth = 64,
                    SupportMultipleContent = false
                })
                {
                    return JToken.ReadFrom(jsonReader);
                }
            }
            catch (JsonReaderException)
            {
                return null;
            }
        }

        private static Encoding ResolveEncoding(HttpContent content)
        {
            string? declaredCharset = content.Headers.ContentType?.CharSet;
            if (declaredCharset is null)
            {
                return Encoding.UTF8;
            }

            string charset = declaredCharset.Trim();
            if (charset.Length == 0)
            {
                return Encoding.UTF8;
            }

            charset = charset.Trim(CharsetTrimCharacters);
            if (charset.Length == 0)
            {
                return Encoding.UTF8;
            }

            try
            {
                return Encoding.GetEncoding(charset);
            }
            catch (ArgumentException)
            {
                return Encoding.UTF8;
            }
            catch (NotSupportedException)
            {
                return Encoding.UTF8;
            }
        }

        private TimeSpan? GetEffectiveTimeout()
        {
            TimeSpan? configuredTimeout = _httpOptions.RequestTimeout == Timeout.InfiniteTimeSpan
                ? null
                : _httpOptions.RequestTimeout;
            TimeSpan? clientTimeout = HttpClient.Timeout == Timeout.InfiniteTimeSpan
                ? null
                : HttpClient.Timeout;

            if (!configuredTimeout.HasValue)
            {
                return clientTimeout;
            }

            if (!clientTimeout.HasValue)
            {
                return configuredTimeout;
            }

            return configuredTimeout.Value <= clientTimeout.Value ? configuredTimeout : clientTimeout;
        }

        private void EnsureRequestSize(long? contentLength)
        {
            if (contentLength.HasValue && contentLength.Value > _httpOptions.MaxRequestContentBytes)
            {
                throw new SmsRequestTooLargeException(_httpOptions.MaxRequestContentBytes);
            }
        }

        private Uri CreateAbsoluteHttpUri(string url)
        {
            Uri? uri;
            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url, UriKind.Absolute, out uri) ||
                uri == null ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException("Gateway URL must be an absolute HTTP or HTTPS URL.", nameof(url));
            }

            if (_httpOptions.RequireHttps && uri.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException("Gateway URL must use HTTPS. Set RequireHttps to false only for controlled testing or a trusted legacy endpoint.", nameof(url));
            }

            return uri;
        }

        private static void AddHeaders(HttpRequestMessage request, IDictionary<string, string>? headers)
        {
            if (headers == null)
            {
                return;
            }

            foreach (KeyValuePair<string, string> header in headers)
            {
                ValidateHeader(header.Key, header.Value);
                bool added = request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                HttpContent? content = request.Content;
                if (!added && content != null)
                {
                    added = content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                if (!added)
                {
                    throw new ArgumentException("Invalid HTTP header name or value.");
                }
            }
        }

        private static void ValidateHeader(string name, string? value)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("HTTP header name cannot be empty.", nameof(name));
            }

            if (ContainsNewLine(name) || ContainsNewLine(value))
            {
                throw new ArgumentException("HTTP headers cannot contain carriage-return or line-feed characters.");
            }
        }

        private static bool ContainsNewLine(string? value)
        {
            return value != null && (value.IndexOf('\r') >= 0 || value.IndexOf('\n') >= 0);
        }

        private static TimeSpan? GetRetryAfter(HttpResponseHeaders headers)
        {
            RetryConditionHeaderValue? retryAfter = headers.RetryAfter;
            TimeSpan? delta = retryAfter?.Delta;
            if (delta.HasValue)
            {
                return delta.Value < TimeSpan.Zero ? TimeSpan.Zero : delta.Value;
            }

            DateTimeOffset? retryDate = retryAfter?.Date;
            if (retryDate.HasValue)
            {
                TimeSpan value = retryDate.Value - DateTimeOffset.UtcNow;
                return value < TimeSpan.Zero ? TimeSpan.Zero : value;
            }

            return null;
        }

        private static string? GetProviderRequestId(HttpResponseHeaders headers)
        {
            foreach (string name in ProviderRequestIdHeaderNames)
            {
                IEnumerable<string>? values;
                if (headers.TryGetValues(name, out values) && values != null)
                {
                    return values.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));
                }
            }

            return null;
        }

        private static bool IsFatalException(Exception exception)
        {
            return exception is OutOfMemoryException ||
                exception is StackOverflowException ||
                exception is AccessViolationException ||
                exception is AppDomainUnloadedException;
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _disposed) != 0)
            {
                throw new ObjectDisposedException(GetType().FullName);
            }
        }

#if NET462
        private static void ConfigureLegacyServicePoint(Uri requestUri)
        {
            ServicePoint servicePoint = ServicePointManager.FindServicePoint(requestUri);
            servicePoint.ConnectionLeaseTimeout = (int)TimeSpan.FromMinutes(5).TotalMilliseconds;
            servicePoint.MaxIdleTime = (int)TimeSpan.FromMinutes(2).TotalMilliseconds;
        }
#endif

        [SuppressMessage(
            "Reliability",
            "CA2000:Dispose objects before losing scope",
            Justification = "The handler ownership is transferred to the process-lifetime HttpClient with disposeHandler set to true.")]
        private static HttpClient CreateSharedClient()
        {
#if NET8_0_OR_GREATER
            var handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                ConnectTimeout = TimeSpan.FromSeconds(10),
                MaxConnectionsPerServer = 32,
                PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                UseCookies = false
            };
#else
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                UseCookies = false
            };
#endif
            return new HttpClient(handler, true)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
        }
    }
}
