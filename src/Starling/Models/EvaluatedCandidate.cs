namespace Starling;

/// <summary>Represents a candidate after eligibility and effective-weight evaluation.</summary>
public sealed class EvaluatedCandidate<TCandidate>
{
    public EvaluatedCandidate(Candidate<TCandidate> candidate, int effectiveWeight, int effectivePriority = 0, CandidateMetrics? metrics = null)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (effectiveWeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(effectiveWeight), effectiveWeight, "The effective weight must be greater than zero.");
        }

        Candidate = candidate;
        EffectiveWeight = effectiveWeight;
        EffectivePriority = effectivePriority;
        Metrics = metrics ?? CandidateMetrics.Empty;
    }

    public Candidate<TCandidate> Candidate { get; }

    public int EffectiveWeight { get; }

    /// <summary>Gets the evaluated failover priority. Lower values are preferred.</summary>
    public int EffectivePriority { get; }

    /// <summary>Gets the application-supplied load observations for this candidate.</summary>
    public CandidateMetrics Metrics { get; }
}
