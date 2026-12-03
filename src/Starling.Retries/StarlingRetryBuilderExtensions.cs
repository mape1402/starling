using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Starling.DependencyInjection;
using Starling.Retries.Internal;

namespace Starling.Retries;

/// <summary>Adds optional durable retry orchestration to an existing Starling registration.</summary>
public static class StarlingRetryBuilderExtensions
{
    public static IStarlingBuilder WithRetries(this IStarlingBuilder builder, Action<IStarlingRetryBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(RetryRegistrationMarker)))
        {
            builder.Services.AddSingleton<RetryRegistrationMarker>();
            builder.Services.TryAddSingleton(TimeProvider.System);
            builder.Services.AddSingleton(new RetryWorkerOptions());
            builder.Services.AddSingleton(typeof(IStarlingRetryStore<,>), typeof(InMemoryRetryStore<,>));
            builder.Services.AddScoped(typeof(IRetryCandidateSelector<,,>), typeof(DefaultRetryCandidateSelector<,,>));
            builder.Services.AddSingleton(typeof(IRetryPayloadSerializer<,>), typeof(SystemTextJsonRetryPayloadSerializer<,>));
            builder.Services.AddSingleton<IStarlingRetryWakeSignal, RetryWakeSignal>();
            builder.Services.AddSingleton<IStarlingRetryNotificationPublisher, NoOpRetryNotificationPublisher>();
            // The publisher is scoped because telemetry sinks may legitimately
            // depend on request/profile-scoped services.
            builder.Services.AddScoped<RetryTelemetryPublisher>();
        }

        configure?.Invoke(new StarlingRetryBuilder(builder.Services));
        return builder;
    }

    /// <summary>Adds a provider-neutral retry telemetry sink.</summary>
    public static IStarlingRetryBuilder AddTelemetrySink<TSink>(this IStarlingRetryBuilder builder, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TSink : class, IStarlingRetryTelemetrySink
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.Add(new ServiceDescriptor(typeof(IStarlingRetryTelemetrySink), typeof(TSink), lifetime));
        return builder;
    }

    internal sealed class RetryRegistrationMarker;
}
