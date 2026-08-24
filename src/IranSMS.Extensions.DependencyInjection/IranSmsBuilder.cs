using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using IranSMS.Abstractions;
using IranSMS.Providers.Kavenegar;
using IranSMS.Providers.MeliPayamak;
using IranSMS.Providers.SmsIr;
using IranSMS.Providers.IpPanel;
using IranSMS.Providers.Bale;
using IranSMS.Providers.Ghasedak;
using IranSMS.Infrastructure;
using IranSMS.Providers.FarazSms;

namespace IranSMS.Extensions.DependencyInjection
{
    /// <summary>Builds named provider registrations backed by <see cref="IHttpClientFactory"/>.</summary>
    public sealed class IranSMSBuilder
    {
        private readonly IServiceCollection _services;
        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal IranSMSBuilder(IServiceCollection services)
        {
            _services = services;
        }

        /// <summary>Registers a named Kavenegar provider.</summary>
        public IranSMSBuilder AddKavenegar(
            string name,
            Action<KavenegarOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateKavenegar, SnapshotKavenegar,
                static (options, client, transport) => new KavenegarSmsProvider(options, client, transport));
        }

        /// <summary>Registers a named SMS.ir provider.</summary>
        public IranSMSBuilder AddSmsIr(
            string name,
            Action<SmsIrOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateSmsIr, SnapshotSmsIr,
                static (options, client, transport) => new SmsIrSmsProvider(options, client, transport));
        }

        /// <summary>Registers a named IPPanel provider.</summary>
        public IranSMSBuilder AddIpPanel(
            string name,
            Action<IpPanelOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateIpPanel, SnapshotIpPanel,
                static (options, client, transport) => new IpPanelSmsProvider(options, client, transport));
        }

        /// <summary>Registers a named MeliPayamak provider.</summary>
        public IranSMSBuilder AddMeliPayamak(
            string name,
            Action<MeliPayamakOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateMeliPayamak, SnapshotMeliPayamak,
                static (options, client, transport) => new MeliPayamakSmsProvider(options, client, transport));
        }

        /// <summary>Registers a named Ghasedak provider.</summary>
        public IranSMSBuilder AddGhasedak(
            string name,
            Action<GhasedakOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateGhasedak, SnapshotGhasedak,
                static (options, client, transport) => new GhasedakSmsProvider(options, client, transport));
        }

        /// <summary>Registers a named Bale messenger provider.</summary>
        public IranSMSBuilder AddBale(
            string name,
            Action<BaleOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateBale, SnapshotBale,
                static (options, client, transport) => new BaleMessageProvider(options, client, transport));
        }

        /// <summary>Registers a named FarazSms provider.</summary>
        public IranSMSBuilder AddFarazSms(
            string name,
            Action<FarazSmsOptions> configure,
            Action<HttpClient>? configureHttpClient = null,
            Action<SmsHttpClientOptions>? configureTransport = null)
        {
            return Add(name, configure, configureHttpClient, configureTransport, ValidateFarazSms, SnapshotFarazSms,
                static (options, client, transport) => new FarazSmsProvider(options, client, transport));
        }

        private IranSMSBuilder Add<TOptions>(
            string name,
            Action<TOptions> configure,
            Action<HttpClient>? configureHttpClient,
            Action<SmsHttpClientOptions>? configureTransport,
            Action<TOptions, SmsHttpClientOptions> validate,
            Func<TOptions, TOptions> snapshot,
            Func<TOptions, HttpClient, SmsHttpClientOptions, ISmsProvider> factory)
            where TOptions : new()
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A provider registration name is required.", nameof(name));
            }

            if (configure == null)
            {
                throw new ArgumentNullException(nameof(configure));
            }

            string normalizedName = name.Trim();
            if (_names.Contains(normalizedName) || HasExistingRegistration(normalizedName))
            {
                throw new InvalidOperationException("Duplicate SMS provider registration: " + normalizedName + ".");
            }

            var providerOptions = new TOptions();
            configure(providerOptions);
            var transportOptions = new SmsHttpClientOptions();
            configureTransport?.Invoke(transportOptions);
            transportOptions.Validate();
            validate(providerOptions, transportOptions);
            providerOptions = snapshot(providerOptions);
            transportOptions = SnapshotTransport(transportOptions);
            _names.Add(normalizedName);
            _services.AddSingleton(new SmsProviderRegistration(normalizedName));
            string clientName = "IranSMS:" + normalizedName;
            IHttpClientBuilder clientBuilder = _services.AddHttpClient(clientName)
                .RemoveAllLoggers()
                .ConfigurePrimaryHttpMessageHandler(static () => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate,
                    ConnectTimeout = TimeSpan.FromSeconds(10),
                    MaxConnectionsPerServer = 32,
                    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2),
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                    UseCookies = false
                })
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
            if (configureHttpClient != null)
            {
                clientBuilder.ConfigureHttpClient(configureHttpClient);
            }

            _services.AddSingleton(serviceProvider =>
            {
                IHttpClientFactory clientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
                HttpClient client = clientFactory.CreateClient(clientName);
                try
                {
                    ISmsProvider provider = factory(providerOptions, client, transportOptions);
                    return new NamedSmsProvider(normalizedName, provider, client);
                }
                catch
                {
                    client.Dispose();
                    throw;
                }
            });

            return this;
        }

        private bool HasExistingRegistration(string name)
        {
            foreach (ServiceDescriptor descriptor in _services)
            {
                if (descriptor.ServiceType == typeof(SmsProviderRegistration) &&
                    descriptor.ImplementationInstance is SmsProviderRegistration registration &&
                    string.Equals(registration.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static KavenegarOptions SnapshotKavenegar(KavenegarOptions options)
        {
            return new KavenegarOptions
            {
                ApiKey = options.ApiKey,
                SenderNumber = options.SenderNumber,
                BaseUrl = options.BaseUrl
            };
        }

        private static SmsIrOptions SnapshotSmsIr(SmsIrOptions options)
        {
            return new SmsIrOptions
            {
                ApiKey = options.ApiKey,
                LineNumber = options.LineNumber,
                BaseUrl = options.BaseUrl,
                BulkBatchSize = options.BulkBatchSize
            };
        }

        private static IpPanelOptions SnapshotIpPanel(IpPanelOptions options)
        {
            return new IpPanelOptions
            {
                ApiKey = options.ApiKey,
                SenderNumber = options.SenderNumber,
                BaseUrl = options.BaseUrl
            };
        }

        private static MeliPayamakOptions SnapshotMeliPayamak(MeliPayamakOptions options)
        {
            return new MeliPayamakOptions
            {
                Username = options.Username,
                PasswordOrApiKey = options.PasswordOrApiKey,
                SenderNumber = options.SenderNumber,
                BaseUrl = options.BaseUrl
            };
        }

        private static GhasedakOptions SnapshotGhasedak(GhasedakOptions options)
        {
            return new GhasedakOptions
            {
                ApiKey = options.ApiKey,
                SenderNumber = options.SenderNumber,
                BaseUrl = options.BaseUrl,
                Agent = options.Agent
            };
        }

        private static FarazSmsOptions SnapshotFarazSms(FarazSmsOptions options)
        {
            return new FarazSmsOptions
            {
                ApiKey = options.ApiKey,
                SenderNumber = options.SenderNumber,
                BaseUrl = options.BaseUrl,
                NumberFormat = options.NumberFormat,
            };
        }

        private static BaleOptions SnapshotBale(BaleOptions options)
        {
            return new BaleOptions
            {
                ApiKey = options.ApiKey,
                BotId = options.BotId,
                Endpoint = options.Endpoint
            };
        }

        private static SmsHttpClientOptions SnapshotTransport(SmsHttpClientOptions options)
        {
            return new SmsHttpClientOptions
            {
                RequestTimeout = options.RequestTimeout,
                MaxRequestContentBytes = options.MaxRequestContentBytes,
                MaxResponseContentBytes = options.MaxResponseContentBytes,
                MaxConcurrentRequests = options.MaxConcurrentRequests,
                RequireHttps = options.RequireHttps
            };
        }

        private static void ValidateKavenegar(KavenegarOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
        }

        private static void ValidateSmsIr(SmsIrOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
            if (options.BulkBatchSize < 1 || options.BulkBatchSize > 100)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.BulkBatchSize,
                    "SmsIrOptions.BulkBatchSize must be between 1 and 100.");
            }
        }

        private static void ValidateIpPanel(IpPanelOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            Require(options.SenderNumber, nameof(options.SenderNumber));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
        }

        private static void ValidateMeliPayamak(MeliPayamakOptions options, SmsHttpClientOptions transport)
        {
            Require(options.Username, nameof(options.Username));
            Require(options.PasswordOrApiKey, nameof(options.PasswordOrApiKey));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
        }

        private static void ValidateGhasedak(GhasedakOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            Require(options.Agent, nameof(options.Agent));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
        }

        private static void ValidateFarazSms(FarazSmsOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            Require(options.SenderNumber, nameof(options.SenderNumber));
            ValidateEndpoint(options.BaseUrl, nameof(options.BaseUrl), transport.RequireHttps);
        }

        private static void ValidateBale(BaleOptions options, SmsHttpClientOptions transport)
        {
            Require(options.ApiKey, nameof(options.ApiKey));
            if (options.BotId <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.BotId,
                    "BaleOptions.BotId must be greater than zero.");
            }

            ValidateEndpoint(options.Endpoint, nameof(options.Endpoint), transport.RequireHttps);
        }

        private static void Require(string? value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(name + " is required.", name);
            }
        }

        private static void ValidateEndpoint(string? value, string name, bool requireHttps)
        {
            Require(value, name);
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? parsedEndpoint) || parsedEndpoint is null)
            {
                throw new ArgumentException(name + " must be an absolute HTTP or HTTPS URL.", name);
            }

            Uri endpoint = parsedEndpoint;
            if (endpoint.Scheme != Uri.UriSchemeHttps && endpoint.Scheme != Uri.UriSchemeHttp)
            {
                throw new ArgumentException(name + " must be an absolute HTTP or HTTPS URL.", name);
            }

            if (requireHttps && endpoint.Scheme != Uri.UriSchemeHttps)
            {
                throw new ArgumentException(name + " must use HTTPS while RequireHttps is enabled.", name);
            }
        }

    }
}
