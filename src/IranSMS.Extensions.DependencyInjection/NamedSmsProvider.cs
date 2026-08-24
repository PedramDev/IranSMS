using System;
using System.Net.Http;
using IranSMS.Abstractions;

namespace IranSMS.Extensions.DependencyInjection
{
    internal sealed class NamedSmsProvider : IDisposable
    {
        private readonly HttpClient _httpClient;
        private int _disposed;

        public NamedSmsProvider(string name, ISmsProvider provider, HttpClient httpClient)
        {
            Name = name;
            Provider = provider;
            _httpClient = httpClient;
        }

        public string Name { get; }

        public ISmsProvider Provider { get; }

        public void Dispose()
        {
            if (System.Threading.Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            if (Provider is IDisposable disposableProvider)
            {
                disposableProvider.Dispose();
            }

            _httpClient.Dispose();
        }
    }
}
