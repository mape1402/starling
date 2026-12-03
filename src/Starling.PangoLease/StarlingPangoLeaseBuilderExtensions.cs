using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Starling.PangoLease;
using Starling.PangoLease.Internal;

namespace Starling.DependencyInjection;

/// <summary>Adds PangoLease-backed candidate-capacity reservations using a previously configured provider.</summary>
public static class StarlingPangoLeaseBuilderExtensions
{
    public static IStarlingBuilder UsePangoLease(this IStarlingBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(global::PangoLease.IPangoLeaseProvider)))
        {
            throw new InvalidOperationException("UsePangoLease requires IPangoLeaseProvider to be registered before AddStarling().UsePangoLease().");
        }

        builder.Services.TryAddScoped(typeof(IPangoLeaseCandidateReservationResolver<,,>), typeof(ExclusiveCandidateReservationResolver<,,>));
        builder.Services.TryAddScoped(typeof(IPangoLeaseLoadBalancer<,,>), typeof(PangoLeaseLoadBalancer<,,>));
        return builder;
    }
}
