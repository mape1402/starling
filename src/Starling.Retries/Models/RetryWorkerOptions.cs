namespace Starling.Retries;

/// <summary>Controls worker polling and durable retry claim duration.</summary>
public sealed class RetryWorkerOptions
{
    public TimeSpan ClaimLeaseDuration { get; set; } = TimeSpan.FromMinutes(1);

    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(1);

    internal void Validate()
    {
        if (ClaimLeaseDuration <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Retry claim lease duration must be positive.");
        }

        if (IdleDelay <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("Retry idle delay must be positive.");
        }
    }
}
