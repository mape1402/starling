namespace Starling.PangoLease;

/// <summary>Resolves the distributed capacity resource and slot count for a candidate.</summary>
public interface IPangoLeaseCandidateReservationResolver<TProfile, TContext, TCandidate>
{
    PangoLeaseCandidateReservation Resolve(
        TContext context,
        string scope,
        Candidate<TCandidate> candidate);
}
