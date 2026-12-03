using Microsoft.Extensions.DependencyInjection;

namespace Starling.DependencyInjection;

/// <summary>Configures PangoLease candidate-capacity resolution for a Starling profile.</summary>
public static class StarlingPangoLeaseProfileBuilderExtensions
{
    public static IStarlingProfileBuilder<TProfile, TContext, TCandidate> UsePangoLeaseReservationResolver<TProfile, TContext, TCandidate, TResolver>(
        this IStarlingProfileBuilder<TProfile, TContext, TCandidate> builder,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TResolver : class, PangoLease.IPangoLeaseCandidateReservationResolver<TProfile, TContext, TCandidate>
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.Add(new ServiceDescriptor(
            typeof(PangoLease.IPangoLeaseCandidateReservationResolver<TProfile, TContext, TCandidate>),
            typeof(TResolver),
            lifetime));
        return builder;
    }
}
