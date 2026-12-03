using System.Text.Json.Serialization;

namespace Starling.Retries;

/// <summary>Advisory message announcing newly scheduled Starling retry work.</summary>
public sealed record StarlingRetryScheduled
{
    [JsonConstructor]
    public StarlingRetryScheduled(string profileId, Guid retryId, DateTimeOffset availableAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileId);
        if (retryId == Guid.Empty)
        {
            throw new ArgumentException("A retry id is required.", nameof(retryId));
        }

        ProfileId = profileId;
        RetryId = retryId;
        AvailableAt = availableAt;
    }

    public string ProfileId { get; }

    public Guid RetryId { get; }

    public DateTimeOffset AvailableAt { get; }
}
