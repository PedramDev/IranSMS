using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using IranSMS.Models;
using IranSMS.Abstractions;
using IranSMS.Providers.FarazSms;
using IranSMS.Providers.Kavenegar;
using IranSMS.Providers.SmsIr;

namespace IranSMS.Extensions.DependencyInjection.Tests;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void Resolver_ResolvesNamedProvidersCaseInsensitively()
    {
        var services = new ServiceCollection();
        services.AddIranSMS(builder => builder
            .AddKavenegar("Primary", options =>
            {
                options.ApiKey = "test-key";
                options.SenderNumber = "1000";
            })
            .AddSmsIr("Fallback", options =>
            {
                options.ApiKey = "test-key";
                options.LineNumber = "3000";
            }));

        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        ISmsProviderResolver resolver = serviceProvider.GetRequiredService<ISmsProviderResolver>();

        ISmsProvider primary = resolver.GetRequiredProvider("primary");
        ISmsProvider fallback = resolver.GetRequiredProvider("FALLBACK");

        Assert.IsType<KavenegarSmsProvider>(primary);
        Assert.IsType<SmsIrSmsProvider>(fallback);
        Assert.Same(primary, resolver.CreateClient("Primary").Provider);
    }

    [Fact]
    public void Resolver_ResolvesNamedFarazSmsProvider()
    {
        var services = new ServiceCollection();
        services.AddIranSMS(builder => builder.AddFarazSms("primary", options =>
        {
            options.ApiKey = "test-key";
            options.SenderNumber = "90008361";
        }));

        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        ISmsProviderResolver resolver = serviceProvider.GetRequiredService<ISmsProviderResolver>();

        ISmsProvider provider = resolver.GetRequiredProvider("primary");
        Assert.IsType<FarazSmsSmsProvider>(provider);
        Assert.Equal("farazsms", provider.Id);
    }

    [Fact]
    public void DuplicateNamesInSingleRegistration_AreRejectedImmediately()
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() => services.AddIranSMS(builder => builder
            .AddKavenegar("primary", options =>
            {
                options.ApiKey = "test-key";
                options.SenderNumber = "1000";
            })
            .AddSmsIr("PRIMARY", options =>
            {
                options.ApiKey = "test-key";
                options.LineNumber = "3000";
            })));
    }

    [Fact]
    public void UnknownName_ReturnsFalseOrThrowsKeyNotFound()
    {
        var services = new ServiceCollection();
        services.AddIranSMS(builder => builder.AddKavenegar("primary", options =>
        {
            options.ApiKey = "test-key";
            options.SenderNumber = "1000";
        }));

        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        ISmsProviderResolver resolver = serviceProvider.GetRequiredService<ISmsProviderResolver>();

        Assert.False(resolver.TryGetProvider("missing", out ISmsProvider? provider));
        Assert.Null(provider);
        Assert.Throws<KeyNotFoundException>(() => resolver.GetRequiredProvider("missing"));
    }


    [Fact]
    public void DuplicateNamesAcrossSeparateRegistrations_AreRejectedImmediately()
    {
        var services = new ServiceCollection();
        services.AddIranSMS(builder => builder.AddKavenegar("primary", options =>
        {
            options.ApiKey = "test-key";
            options.SenderNumber = "1000";
        }));

        Assert.Throws<InvalidOperationException>(() => services.AddIranSMS(builder =>
            builder.AddSmsIr("PRIMARY", options =>
            {
                options.ApiKey = "test-key";
                options.LineNumber = "3000";
            })));
    }

    [Fact]
    public void InvalidProviderConfiguration_IsRejectedDuringRegistration()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() => services.AddIranSMS(builder =>
            builder.AddKavenegar("primary", options => options.SenderNumber = "1000")));
        Assert.Throws<ArgumentException>(() => services.AddIranSMS(builder =>
            builder.AddFarazSms("farazsms", options => options.ApiKey = "test-key")));
        Assert.Throws<ArgumentOutOfRangeException>(() => services.AddIranSMS(builder =>
            builder.AddSmsIr("smsir", options =>
            {
                options.ApiKey = "test-key";
                options.LineNumber = "3000";
                options.BulkBatchSize = 101;
            })));
    }

    [Fact]
    public void HttpEndpoint_IsRejectedUnlessExplicitlyAllowed()
    {
        var rejectedServices = new ServiceCollection();
        Assert.Throws<ArgumentException>(() => rejectedServices.AddIranSMS(builder =>
            builder.AddKavenegar("primary", options =>
            {
                options.ApiKey = "test-key";
                options.BaseUrl = "http://legacy.test/v1/";
            })));

        var allowedServices = new ServiceCollection();
        allowedServices.AddIranSMS(builder => builder.AddKavenegar(
            "primary",
            options =>
            {
                options.ApiKey = "test-key";
                options.BaseUrl = "http://legacy.test/v1/";
            },
            configureTransport: transport => transport.RequireHttps = false));

        using ServiceProvider serviceProvider = allowedServices.BuildServiceProvider(validateScopes: true);
        Assert.IsType<KavenegarSmsProvider>(
            serviceProvider.GetRequiredService<ISmsProviderResolver>().GetRequiredProvider("primary"));
    }

    [Fact]
    public void MutableOptionsAreSnapshottedAtRegistration()
    {
        var services = new ServiceCollection();
        KavenegarOptions? configuredOptions = null;
        services.AddIranSMS(builder => builder.AddKavenegar("primary", options =>
        {
            configuredOptions = options;
            options.ApiKey = "original-key";
            options.SenderNumber = "1000";
            options.BaseUrl = "https://api.kavenegar.com/v1/";
        }));

        KavenegarOptions mutableOptions = Assert.IsType<KavenegarOptions>(configuredOptions);
        mutableOptions.ApiKey = "mutated-key";
        mutableOptions.BaseUrl = "https://mutated.invalid/";

        using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
        var provider = Assert.IsType<KavenegarSmsProvider>(
            serviceProvider.GetRequiredService<ISmsProviderResolver>().GetRequiredProvider("primary"));
        FieldInfo field = typeof(KavenegarSmsProvider).GetField("_options", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var snapshot = Assert.IsType<KavenegarOptions>(field.GetValue(provider));

        Assert.Equal("original-key", snapshot.ApiKey);
        Assert.Equal("https://api.kavenegar.com/v1/", snapshot.BaseUrl);
    }

    [Fact]
    public async Task ServiceProviderDisposal_DisposesResolvedProviderButNotBeforeShutdown()
    {
        var services = new ServiceCollection();
        services.AddIranSMS(builder => builder.AddKavenegar("primary", options =>
        {
            options.ApiKey = "test-key";
            options.SenderNumber = "1000";
        }));

        var serviceProvider = services.BuildServiceProvider(validateScopes: true);
        ISmsProvider provider = serviceProvider
            .GetRequiredService<ISmsProviderResolver>()
            .GetRequiredProvider("primary");

        serviceProvider.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "test")));
    }

    [Fact]
    public void EmptyRegistrationName_IsRejected()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() => services.AddIranSMS(builder =>
            builder.AddKavenegar(" ", _ => { })));
    }
}
