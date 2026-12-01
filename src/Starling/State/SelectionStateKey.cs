namespace Starling;

/// <summary>Identifies state for one strategy, profile, and candidate-set scope.</summary>
public sealed record SelectionStateKey
{
    public SelectionStateKey(string profileId, string strategy, string scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        ArgumentException.ThrowIfNullOrWhiteSpace(strategy);
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);

        ProfileId = profileId;
        Strategy = strategy;
        Scope = scope;
    }

    public string ProfileId { get; }

    public string Strategy { get; }

    public string Scope { get; }
}
