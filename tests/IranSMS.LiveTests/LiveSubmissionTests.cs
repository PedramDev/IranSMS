using IranSMS.Abstractions;
using IranSMS.Models;
using IranSMS.Providers.Bale;
using IranSMS.Providers.FarazSms;
using IranSMS.Providers.Ghasedak;
using IranSMS.Providers.IpPanel;
using IranSMS.Providers.Kavenegar;
using IranSMS.Providers.MeliPayamak;
using IranSMS.Providers.SmsIr;

namespace IranSMS.LiveTests;

public sealed class LiveSubmissionTests
{
    [Fact]
    public async Task ExplicitLiveSubmission_IsAcceptedByConfiguredProvider()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("IranSMS_RUN_LIVE_TESTS"), "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        string recipient = Required("IranSMS_LIVE_RECIPIENT");
        string providerName = Required("IranSMS_LIVE_PROVIDER");
        string message = Environment.GetEnvironmentVariable("IranSMS_LIVE_MESSAGE")
            ?? "IranSMS live contract test";
        ISmsProvider provider = CreateProvider(providerName);
        try
        {
            SmsSendResult result = await provider.SendTextAsync(
                new SmsTextMessage(new[] { recipient }, message));

            Assert.True(result.IsSuccess, result.Error?.Message ?? result.ProviderMessage ?? "Gateway rejected the live request.");
            Assert.Equal(SmsSubmissionStatus.Accepted, result.SubmissionStatus);
        }
        finally
        {
            (provider as IDisposable)?.Dispose();
        }
    }

    private static ISmsProvider CreateProvider(string providerName)
    {
        switch (providerName.Trim().ToLowerInvariant())
        {
            case "smsir":
                return new SmsIrSmsProvider(new SmsIrOptions
                {
                    ApiKey = Required("SMSIR_API_KEY"),
                    LineNumber = Required("SMSIR_LINE_NUMBER")
                });
            case "kavenegar":
                return new KavenegarSmsProvider(new KavenegarOptions
                {
                    ApiKey = Required("KAVENEGAR_API_KEY"),
                    SenderNumber = Required("KAVENEGAR_SENDER_NUMBER")
                });
            case "ippanel":
                return new IpPanelSmsProvider(new IpPanelOptions
                {
                    ApiKey = Required("IPPANEL_API_KEY"),
                    SenderNumber = Required("IPPANEL_SENDER_NUMBER")
                });
            case "melipayamak":
                return new MeliPayamakSmsProvider(new MeliPayamakOptions
                {
                    Username = Required("MELIPAYAMAK_USERNAME"),
                    PasswordOrApiKey = Required("MELIPAYAMAK_PASSWORD_OR_API_KEY"),
                    SenderNumber = Required("MELIPAYAMAK_SENDER_NUMBER")
                });
            case "ghasedak":
                return new GhasedakSmsProvider(new GhasedakOptions
                {
                    ApiKey = Required("GHASEDAK_API_KEY"),
                    SenderNumber = Required("GHASEDAK_SENDER_NUMBER")
                });
            case "bale":
                return new BaleMessageProvider(new BaleOptions
                {
                    ApiKey = Required("BALE_API_KEY"),
                    BotId = RequiredInt64("BALE_BOT_ID")
                });
            case "farazsms":
                return new FarazSmsSmsProvider(new FarazSmsOptions
                {
                    ApiKey = Required("FARAZSMS_API_KEY"),
                    SenderNumber = Required("FARAZSMS_SENDER_NUMBER")
                });
            default:
                throw new InvalidOperationException(
                    "IranSMS_LIVE_PROVIDER must be smsir, kavenegar, ippanel, melipayamak, ghasedak, bale, or farazsms.");
        }
    }

    private static string Required(string name)
    {
        return Environment.GetEnvironmentVariable(name)
            ?? throw new InvalidOperationException(name + " is required for live tests.");
    }

    private static long RequiredInt64(string name)
    {
        string value = Required(name);
        return long.TryParse(value, out long parsed) && parsed > 0
            ? parsed
            : throw new InvalidOperationException(name + " must be a positive Int64 value.");
    }
}
