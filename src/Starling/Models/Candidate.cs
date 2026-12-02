namespace Starling;

/// <summary>Represents a selectable destination and its base capacity and priority hints.</summary>
public sealed class Candidate<TCandidate>
{
    public Candidate(string id, TCandidate value, int baseWeight = 1, int basePriority = 0)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        if (baseWeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(baseWeight), baseWeight, "The base weight must be greater than zero.");
        }

        Id = id;
        Value = value;
        BaseWeight = baseWeight;
        BasePriority = basePriority;
    }

    /// <summary>Gets the stable identifier used for deterministic selection state.</summary>
    public string Id { get; }

    /// <summary>Gets the application-owned destination.</summary>
    public TCandidate Value { get; }

    /// <summary>Gets the default relative capacity used when no custom weight resolver is configured.</summary>
    public int BaseWeight { get; }

    /// <summary>Gets the default failover priority. Lower values are preferred.</summary>
    public int BasePriority { get; }
}
