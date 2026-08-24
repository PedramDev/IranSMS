using IranSMS.Models;
using IranSMS.Utilities;

namespace PackageSmoke.Net462
{
    internal static class Program
    {
        private static int Main()
        {
            var message = new SmsTextMessage(
                new[] { IranianPhoneNumber.NormalizeLocalOrOriginal("+989121234567") },
                "smoke");
            return message.Recipients.Count == 1 ? 0 : 1;
        }
    }
}
