using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Starling.CrowCast;
using Starling.CrowCast.Internal;

namespace Starling.DependencyInjection;

/// <summary>Adds Starling's CrowCast adapters using a previously configured cluster.</summary>
public static class StarlingCrowCastServiceCollectionExtensions
{
    public static IStarlingBuilder UseCrowCast(this IStarlingBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        if (!builder.Services.Any(static descriptor => descriptor.ServiceType == typeof(global::CrowCast.ICrowCast)))
        {
            throw new InvalidOperationException("UseCrowCast requires ICrowCast to be registered before AddStarling().UseCrowCast().");
        }

        builder.Services.TryAddSingleton<IStarlingCandidateSetInvalidationPublisher, CrowCastCandidateSetInvalidationPublisher>();
        return builder;
    }
}
