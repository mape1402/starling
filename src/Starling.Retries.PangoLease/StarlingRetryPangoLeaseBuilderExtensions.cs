using Microsoft.Extensions.DependencyInjection;

namespace Starling.Retries;

/// <summary>Uses PangoLease reservations while executing Starling retry work.</summary>
public static class StarlingRetryPangoLeaseBuilderExtensions
{
    /// <summary>Protects retry handler execution with a distributed candidate-capacity reservation.</summary>
    public static IStarlingRetryBuilder UsePangoLease(this IStarlingRetryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(global::PangoLease.IPangoLeaseProvider)))
        {
            throw new InvalidOperationException("UsePangoLease requires IPangoLeaseProvider to be registered before AddStarling().WithRetries(retries => retries.UsePangoLease()).");
        }

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(Starling.PangoLease.IPangoLeaseLoadBalancer<,,>)))
        {
            throw new InvalidOperationException("UsePangoLease requires AddStarling().UsePangoLease() before configuring retry reservations.");
        }

        RemoveSelectors(builder.Services);
        builder.Services.AddScoped(typeof(IRetryCandidateSelector<,,>), typeof(PangoLeaseRetryCandidateSelector<,,>));
        return builder;
    }

    private static void RemoveSelectors(IServiceCollection services)
    {
        for (var index = services.Count - 1; index >= 0; index--)
        {
            if (services[index].ServiceType == typeof(IRetryCandidateSelector<,,>))
            {
                services.RemoveAt(index);
            }
        }
    }
}
