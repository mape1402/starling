namespace Starling;

/// <summary>Represents a candidate after eligibility and effective-weight evaluation.</summary>
public sealed class EvaluatedCandidate<TCandidate>
{
    public EvaluatedCandidate(Candidate<TCandidate> candidate, int effectiveWeight)
    {
        ArgumentNullException.ThrowIfNull(candidate);

        if (effectiveWeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(effectiveWeight), effectiveWeight, "The effective weight must be greater than zero.");
        }

        Candidate = candidate;
        EffectiveWeight = effectiveWeight;
    }

    public Candidate<TCandidate> Candidate { get; }

    public int EffectiveWeight { get; }
}
