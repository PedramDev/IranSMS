using IranSMS.Abstractions;

namespace IranSMS.Extensions.DependencyInjection
{
    /// <summary>Resolves named SMS providers registered in a dependency-injection container.</summary>
    public interface ISmsProviderResolver
    {
        /// <summary>Gets a required named provider.</summary>
        /// <param name="name">The registration name.</param>
        /// <returns>The registered provider.</returns>
        /// <exception cref="System.Collections.Generic.KeyNotFoundException">No provider has the requested name.</exception>
        ISmsProvider GetRequiredProvider(string name);

        /// <summary>Attempts to get a named provider.</summary>
        /// <param name="name">The registration name.</param>
        /// <param name="provider">The provider when found.</param>
        /// <returns><see langword="true"/> when a matching provider exists.</returns>
        bool TryGetProvider(string name, out ISmsProvider? provider);

        /// <summary>Creates a lightweight <see cref="SmsClient"/> for a named provider.</summary>
        /// <param name="name">The registration name.</param>
        /// <returns>A client backed by the registered provider.</returns>
        SmsClient CreateClient(string name);
    }
}
