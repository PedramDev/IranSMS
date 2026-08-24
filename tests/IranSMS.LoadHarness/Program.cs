using System.Net;
using IranSMS.Infrastructure;
using IranSMS.Models;
using IranSMS.Providers.SmsIr;

const int iterations = 20_000;
const int parallelism = 16;
int active = 0;
int maximumActive = 0;
long requests = 0;

using var client = new HttpClient(new DelegateHandler(async (_, cancellationToken) =>
{
    int current = Interlocked.Increment(ref active);
    UpdateMaximum(ref maximumActive, current);
    try
    {
        await Task.Yield();
        Interlocked.Increment(ref requests);
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("{\"status\":1,\"data\":{\"packId\":\"load\"}}")
        };
    }
    finally
    {
        Interlocked.Decrement(ref active);
    }
}))
{
    Timeout = Timeout.InfiniteTimeSpan
};
using var provider = new SmsIrSmsProvider(
    new SmsIrOptions { ApiKey = "load-key", LineNumber = "3000", BulkBatchSize = 1 },
    client,
    new SmsHttpClientOptions { MaxConcurrentRequests = parallelism });

ForceGc();
long before = GC.GetTotalMemory(forceFullCollection: true);
var tasks = new List<Task>(parallelism);
for (int worker = 0; worker < parallelism; worker++)
{
    tasks.Add(RunWorkerAsync(worker));
}
await Task.WhenAll(tasks);
ForceGc();
long after = GC.GetTotalMemory(forceFullCollection: true);
long growth = after - before;

Console.WriteLine($"Requests: {requests}");
Console.WriteLine($"Maximum active requests: {maximumActive}");
Console.WriteLine($"Managed memory growth after full GC: {growth} bytes");

if (requests != iterations || maximumActive > parallelism || growth > 32L * 1024L * 1024L)
{
    return 1;
}
return 0;

async Task RunWorkerAsync(int worker)
{
    for (int index = worker; index < iterations; index += parallelism)
    {
        SmsSendResult result = await provider.SendTextAsync(
            new SmsTextMessage(new[] { "09120000000" }, "load"));
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException(result.Error?.Message ?? "Unexpected load-test failure.");
        }
    }
}

static void ForceGc()
{
    GC.Collect();
    GC.WaitForPendingFinalizers();
    GC.Collect();
}

static void UpdateMaximum(ref int target, int candidate)
{
    int current;
    do
    {
        current = Volatile.Read(ref target);
        if (candidate <= current)
        {
            return;
        }
    }
    while (Interlocked.CompareExchange(ref target, candidate, current) != current);
}

sealed class DelegateHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _callback;

    public DelegateHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> callback)
    {
        _callback = callback;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        return _callback(request, cancellationToken);
    }
}
