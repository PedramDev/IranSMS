using System;
using System.Collections.Generic;
using IranSMS.Abstractions;

namespace IranSMS.Extensions.DependencyInjection
{
    internal sealed class SmsProviderResolver : ISmsProviderResolver
    {
        private readonly Dictionary<string, ISmsProvider> _providers;

        public SmsProviderResolver(IEnumerable<NamedSmsProvider> providers)
        {
            if (providers == null)
            {
                throw new ArgumentNullException(nameof(providers));
            }

            var values = new Dictionary<string, ISmsProvider>(StringComparer.OrdinalIgnoreCase);
            foreach (NamedSmsProvider registration in providers)
            {
                if (!values.TryAdd(registration.Name, registration.Provider))
                {
                    throw new InvalidOperationException("Duplicate SMS provider registration: " + registration.Name + ".");
                }
            }

            _providers = values;
        }

        public ISmsProvider GetRequiredProvider(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("A provider registration name is required.", nameof(name));
            }

            ISmsProvider? provider;
            if (!_providers.TryGetValue(name.Trim(), out provider) || provider == null)
            {
                throw new KeyNotFoundException("No SMS provider is registered with the name '" + name.Trim() + "'.");
            }

            return provider;
        }

        public bool TryGetProvider(string name, out ISmsProvider? provider)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                provider = null;
                return false;
            }

            return _providers.TryGetValue(name.Trim(), out provider);
        }

        public SmsClient CreateClient(string name)
        {
            return new SmsClient(GetRequiredProvider(name));
        }
    }
}
