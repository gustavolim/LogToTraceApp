using LogToTraceApp;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = Host.CreateDefaultBuilder(args);
builder.ConfigureServices((context, services) =>
{
    var config = context.Configuration.GetSection("LogMonitor").Get<LogMonitorConfig>();

    services.AddSingleton(config);
    services.AddHostedService<LogMonitorService>();

    services.AddOpenTelemetry()
        .WithTracing(tracerProviderBuilder =>
        {
            tracerProviderBuilder
                .SetResourceBuilder(ResourceBuilder.CreateDefault().AddService(config.ServiceName))
                .AddSource("LogTraceSource")
                .AddOtlpExporter(otlp =>
                {
                    otlp.Endpoint = new Uri(config.OtlpEndpoint);
                });
        });
});

await builder.RunConsoleAsync();

public record LogMonitorConfig
{
    public string ServiceName { get; set; }
    public string OtlpEndpoint { get; set; }
    public Dictionary<string, string> LogTypes { get; set; }
    public List<LogSource> Applications { get; set; }
}

public record LogSource
{
    public string ApplicationName { get; set; }
    public string LogFilePath { get; set; }
}
