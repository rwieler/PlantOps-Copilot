using System.Diagnostics;
using Microsoft.Extensions.AI;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace PlantOps.Agent;

/// <summary>
/// Traces of an investigation: model requests, tool calls and, through the MCP server, the work
/// done there. Questions and answers are not recorded, only names, durations and token counts.
/// </summary>
public static class AgentTelemetry
{
    public const string SourceName = "PlantOps.Agent";

    internal static ActivitySource Source { get; } = new(SourceName);

    /// <summary>Exports with OTLP when the standard variable OTEL_EXPORTER_OTLP_ENDPOINT is set. Otherwise returns null.</summary>
    public static IDisposable? Start()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT")))
        {
            return null;
        }

        var resource = ResourceBuilder.CreateDefault().AddService("plantops-agent");
        var traces = Sdk.CreateTracerProviderBuilder()
            .SetResourceBuilder(resource)
            .AddSource(SourceName, "Experimental.ModelContextProtocol")
            .AddOtlpExporter()
            .Build();
        var metrics = Sdk.CreateMeterProviderBuilder()
            .SetResourceBuilder(resource)
            .AddMeter(SourceName)
            .AddOtlpExporter()
            .Build();
        return new Providers(traces, metrics);
    }

    internal static IChatClient Observe(IChatClient client) =>
        client.AsBuilder().UseOpenTelemetry(sourceName: SourceName).Build();

    private sealed class Providers(TracerProvider traces, MeterProvider metrics) : IDisposable
    {
        public void Dispose()
        {
            // Disposing sends what is still in memory.
            traces.Dispose();
            metrics.Dispose();
        }
    }
}
