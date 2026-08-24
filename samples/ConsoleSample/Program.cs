using IranSMS;
using IranSMS.Infrastructure;
using IranSMS.Providers.SmsIr;
using IranSMS.Models;

string apiKey = Environment.GetEnvironmentVariable("SMSIR_API_KEY")
    ?? throw new InvalidOperationException("SMSIR_API_KEY is required.");
string lineNumber = Environment.GetEnvironmentVariable("SMSIR_LINE_NUMBER")
    ?? throw new InvalidOperationException("SMSIR_LINE_NUMBER is required.");

using var provider = new SmsIrSmsProvider(
    new SmsIrOptions
    {
        ApiKey = apiKey,
        LineNumber = lineNumber
    },
    httpOptions: new SmsHttpClientOptions
    {
        RequestTimeout = TimeSpan.FromSeconds(20),
        MaxRequestContentBytes = 1024 * 1024,
        MaxResponseContentBytes = 256 * 1024,
        MaxConcurrentRequests = 16
    });

var client = new SmsClient(provider);
using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));

string[] recipients = { "09120000000" };
SmsPatternParameter[] parameters =
{
    new("Code", "481927")
};

SmsSendResult result = await client.SendPatternAsync(
    recipients,
    "123456",
    parameters,
    cancellation.Token);

Console.WriteLine($"Provider: {result.ProviderId}");
Console.WriteLine($"Submission: {result.SubmissionStatus}");
Console.WriteLine($"Accepted: {result.SuccessCount}, failed: {result.FailureCount}");
foreach (SmsRecipientFailure failure in result.Failures)
{
    Console.WriteLine($"{failure.Recipient}: [{failure.Code}] {failure.Message}");
}
