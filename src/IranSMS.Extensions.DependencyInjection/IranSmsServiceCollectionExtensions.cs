using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace IranSMS.Extensions.DependencyInjection
{
    /// <summary>Registers IranSMS providers in a Microsoft dependency-injection container.</summary>
    public static class IranSMSServiceCollectionExtensions
    {
        /// <summary>Registers named SMS providers and the provider resolver.</summary>
        /// <param name="services">The service collection.</param>
        /// <param name="configure">The provider registration callback.</param>
        /// <returns>The same service collection.</returns>
        public static IServiceCollection AddIranSMS(
            this IServiceCollection services,
            Action<IranSMSBuilder> configure)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (configure == null)
            {
                throw new ArgumentNullException(nameof(configure));
            }

            services.TryAddSingleton<ISmsProviderResolver, SmsProviderResolver>();
            configure(new IranSMSBuilder(services));
            return services;
        }
    }
}
