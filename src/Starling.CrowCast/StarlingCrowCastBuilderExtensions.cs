using CrowCast.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Starling.CrowCast.Internal;

namespace Starling.CrowCast;

/// <summary>Registers Starling's application message contracts on a configured CrowCast builder.</summary>
public static class StarlingCrowCastBuilderExtensions
{
    public const string CandidateSetInvalidatedMessageType = "starling.candidate-set.invalidated.v1";

    public static CrowCastBuilder AddStarlingMessages(this CrowCastBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddMessageHandler<StarlingCandidateSetInvalidated, CandidateSetInvalidationMessageHandler>(CandidateSetInvalidatedMessageType);
    }
}
