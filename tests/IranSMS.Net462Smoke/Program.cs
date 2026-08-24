using System;
using IranSMS.Models;
using IranSMS.Providers.Kavenegar;
using IranSMS.Utilities;

namespace IranSMS.Net462Smoke
{
    internal static class Program
    {
        private static int Main()
        {
            string normalized = IranianPhoneNumber.NormalizeLocalOrOriginal("+989121234567");
            var message = new SmsTextMessage(new[] { normalized }, "smoke");
            using (var provider = new KavenegarSmsProvider(new KavenegarOptions
            {
                ApiKey = "not-used",
                SenderNumber = "1000"
            }))
            {
                return message.Recipients.Count == 1 && provider.Id == "kavenegar" ? 0 : 1;
            }
        }
    }
}
