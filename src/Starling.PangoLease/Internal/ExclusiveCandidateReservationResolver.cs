using System.Text;

namespace Starling.PangoLease.Internal;

internal sealed class ExclusiveCandidateReservationResolver<TProfile, TContext, TCandidate>
    : IPangoLeaseCandidateReservationResolver<TProfile, TContext, TCandidate>
{
    public PangoLeaseCandidateReservation Resolve(TContext context, string scope, Candidate<TCandidate> candidate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        ArgumentNullException.ThrowIfNull(candidate);

        return new PangoLeaseCandidateReservation(
            $"starling:capacity:v1:{Encode(typeof(TProfile).FullName!)}:{Encode(scope)}:{Encode(candidate.Id)}",
            capacity: 1);
    }

    private static string Encode(string value) => Convert.ToHexString(Encoding.UTF8.GetBytes(value));
}
