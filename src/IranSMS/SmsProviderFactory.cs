using System.Net.Http;
using IranSMS.Abstractions;
using IranSMS.Providers.Bale;
using IranSMS.Providers.Ghasedak;
using IranSMS.Providers.Kavenegar;
using IranSMS.Infrastructure;
using IranSMS.Providers.IpPanel;
using IranSMS.Providers.MeliPayamak;
using IranSMS.Providers.SmsIr;
using IranSMS.Providers.FarazSms;

namespace IranSMS
{
    /// <summary>Creates built-in provider implementations without a dependency-injection container.</summary>
    public static class SmsProviderFactory
    {
        /// <summary>Creates a Kavenegar provider.</summary>
        public static ISmsProvider Kavenegar(
            KavenegarOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new KavenegarSmsProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates an SMS.ir provider.</summary>
        public static ISmsProvider SmsIr(
            SmsIrOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new SmsIrSmsProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates an IPPanel provider.</summary>
        public static ISmsProvider IpPanel(
            IpPanelOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new IpPanelSmsProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates a MeliPayamak provider.</summary>
        public static ISmsProvider MeliPayamak(
            MeliPayamakOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new MeliPayamakSmsProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates a Ghasedak provider.</summary>
        public static ISmsProvider Ghasedak(
            GhasedakOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new GhasedakSmsProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates a Bale messenger provider.</summary>
        public static ISmsProvider Bale(
            BaleOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new BaleMessageProvider(options, httpClient, httpOptions);
        }

        /// <summary>Creates a Bale messenger provider.</summary>
        public static ISmsProvider FarazSms(
            FarazSmsOptions options,
            HttpClient? httpClient = null,
            SmsHttpClientOptions? httpOptions = null)
        {
            return new FarazSmsProvider(options, httpClient, httpOptions);
        }
    }
}
