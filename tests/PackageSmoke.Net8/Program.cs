using Microsoft.Extensions.DependencyInjection;
using IranSMS.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddIranSMS(builder => builder.AddKavenegar("primary", options =>
{
    options.ApiKey = "not-used";
    options.SenderNumber = "1000";
}));
using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
ISmsProviderResolver resolver = provider.GetRequiredService<ISmsProviderResolver>();
return resolver.GetRequiredProvider("primary").Id == "kavenegar" ? 0 : 1;
