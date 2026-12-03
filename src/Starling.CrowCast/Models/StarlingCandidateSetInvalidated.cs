using System.Text.Json.Serialization;

namespace Starling.CrowCast;

/// <summary>Identifies a dynamic Starling candidate set that peers should refresh.</summary>
public sealed record StarlingCandidateSetInvalidated
{
    [JsonConstructor]
    public StarlingCandidateSetInvalidated(string profileId, string scope, DateTimeOffset occurredAt)
    {
        if (string.IsNullOrWhiteSpace(profileId))
        {
            throw new ArgumentException("A profile id is required.", nameof(profileId));
        }

        if (string.IsNullOrWhiteSpace(scope))
        {
            throw new ArgumentException("A scope is required.", nameof(scope));
        }

        ProfileId = profileId;
        Scope = scope;
        OccurredAt = occurredAt;
    }

    public StarlingCandidateSetInvalidated(string profileId, string scope)
        : this(profileId, scope, DateTimeOffset.UtcNow)
    {
    }

    public string ProfileId { get; }

    public string Scope { get; }

    public DateTimeOffset OccurredAt { get; }
}
