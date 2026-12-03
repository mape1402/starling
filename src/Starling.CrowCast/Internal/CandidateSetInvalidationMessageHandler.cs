using CrowCast.Messaging;

namespace Starling.CrowCast.Internal;

internal sealed class CandidateSetInvalidationMessageHandler(IEnumerable<IStarlingCandidateSetInvalidationHandler> handlers)
    : ICrowCastMessageHandler<StarlingCandidateSetInvalidated>
{
    public async ValueTask HandleAsync(
        CrowCastMessageContext<StarlingCandidateSetInvalidated> context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        foreach (var handler in handlers)
        {
            await handler.HandleAsync(context.Message, cancellationToken).ConfigureAwait(false);
        }
    }
}
