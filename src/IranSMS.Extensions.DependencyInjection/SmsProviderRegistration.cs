namespace IranSMS.Extensions.DependencyInjection
{
    internal sealed class SmsProviderRegistration
    {
        public SmsProviderRegistration(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }
}
