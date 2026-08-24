using Microsoft.Extensions.DependencyInjection;
using IranSMS.Extensions.DependencyInjection;
using IranSMS.Models;

string apiKey = Environment.GetEnvironmentVariable("SMSIR_API_KEY")
    ?? throw new InvalidOperationException("SMSIR_API_KEY is required.");
string lineNumber = Environment.GetEnvironmentVariable("SMSIR_LINE_NUMBER")
    ?? throw new InvalidOperationException("SMSIR_LINE_NUMBER is required.");

var services = new ServiceCollection();
services.AddIranSMS(builder => builder.AddSmsIr("primary", options =>
{
    options.ApiKey = apiKey;
    options.LineNumber = lineNumber;
}));

using ServiceProvider serviceProvider = services.BuildServiceProvider(validateScopes: true);
ISmsProviderResolver resolver = serviceProvider.GetRequiredService<ISmsProviderResolver>();
string[] recipients = { "09120000000" };
SmsSendResult result = await resolver.CreateClient("primary").SendTextAsync(
    recipients,
    "Production test");
Console.WriteLine($"Submission: {result.SubmissionStatus}; accepted: {result.SuccessCount}; failed: {result.FailureCount}");
