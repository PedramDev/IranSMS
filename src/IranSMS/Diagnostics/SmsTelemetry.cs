using System;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Reflection;

namespace IranSMS.Diagnostics
{
    internal static class SmsTelemetry
    {
        private static readonly string Version = ResolveVersion();
        private static readonly ActivitySource ActivitySource = new ActivitySource(SmsDiagnostics.ActivitySourceName, Version);
        private static readonly Meter Meter = new Meter(SmsDiagnostics.MeterName, Version);
        private static readonly Counter<long> Requests = Meter.CreateCounter<long>("IranSMS.requests", "{request}", "Gateway HTTP requests.");
        private static readonly Counter<long> HttpSuccesses = Meter.CreateCounter<long>("IranSMS.http.successes", "{request}", "Gateway HTTP responses with a successful status code.");
        private static readonly Counter<long> Failures = Meter.CreateCounter<long>("IranSMS.failures", "{request}", "Failed gateway HTTP requests.");
        private static readonly Counter<long> Timeouts = Meter.CreateCounter<long>("IranSMS.timeouts", "{request}", "Gateway HTTP timeouts.");
        private static readonly Counter<long> Cancellations = Meter.CreateCounter<long>("IranSMS.cancellations", "{request}", "Gateway requests cancelled by the caller.");
        private static readonly Counter<long> RateLimited = Meter.CreateCounter<long>("IranSMS.rate_limited", "{request}", "Gateway HTTP 429 responses.");
        private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("IranSMS.request.duration", "ms", "Gateway HTTP request duration.");

        public static Activity? StartRequest(string providerId, string operation)
        {
            Requests.Add(1, Tags(providerId, operation));
            Activity? activity = ActivitySource.StartActivity("sms.gateway.request", ActivityKind.Client);
            if (activity != null)
            {
                activity.SetTag("messaging.system", "sms");
                activity.SetTag("sms.provider", providerId);
                activity.SetTag("sms.operation", operation);
            }

            return activity;
        }

        public static void RecordResponse(
            Activity? activity,
            string providerId,
            string operation,
            HttpStatusCode statusCode,
            TimeSpan elapsed)
        {
            int status = (int)statusCode;
            bool success = status >= 200 && status <= 299;
            Duration.Record(elapsed.TotalMilliseconds, Tags(providerId, operation));
            if (success)
            {
                HttpSuccesses.Add(1, Tags(providerId, operation));
            }
            else
            {
                Failures.Add(1, Tags(providerId, operation));
            }

            if (status == 429)
            {
                RateLimited.Add(1, Tags(providerId, operation));
            }

            if (activity != null)
            {
                activity.SetTag("http.response.status_code", status);
                activity.SetStatus(success ? ActivityStatusCode.Ok : ActivityStatusCode.Error);
                activity.Dispose();
            }
        }


        public static void RecordCancellation(
            Activity? activity,
            string providerId,
            string operation,
            TimeSpan elapsed)
        {
            Duration.Record(elapsed.TotalMilliseconds, Tags(providerId, operation));
            Cancellations.Add(1, Tags(providerId, operation));
            if (activity != null)
            {
                activity.SetTag("error.type", "caller_cancellation");
                activity.SetStatus(ActivityStatusCode.Error);
                activity.Dispose();
            }
        }

        public static void RecordException(
            Activity? activity,
            string providerId,
            string operation,
            Exception exception,
            TimeSpan elapsed,
            bool timeout)
        {
            Duration.Record(elapsed.TotalMilliseconds, Tags(providerId, operation));
            Failures.Add(1, Tags(providerId, operation));
            if (timeout)
            {
                Timeouts.Add(1, Tags(providerId, operation));
            }

            if (activity != null)
            {
                activity.SetTag("error.type", exception.GetType().FullName);
                activity.SetStatus(ActivityStatusCode.Error);
                activity.Dispose();
            }
        }


        private static string ResolveVersion()
        {
            Assembly assembly = typeof(SmsTelemetry).Assembly;
            object[] attributes = assembly.GetCustomAttributes(typeof(AssemblyInformationalVersionAttribute), false);
            if (attributes.Length > 0 && attributes[0] is AssemblyInformationalVersionAttribute information)
            {
                string value = information.InformationalVersion;
                int metadataSeparator = value.IndexOf('+');
                return metadataSeparator >= 0 ? value.Substring(0, metadataSeparator) : value;
            }

            return assembly.GetName().Version?.ToString() ?? "unknown";
        }

        private static TagList Tags(string providerId, string operation)
        {
            var tags = new TagList
            {
                { "provider", providerId },
                { "operation", operation }
            };
            return tags;
        }
    }
}
