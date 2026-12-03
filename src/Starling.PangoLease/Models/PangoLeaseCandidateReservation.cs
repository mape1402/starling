namespace Starling.PangoLease;

/// <summary>Describes the resource family and available distributed capacity for a candidate.</summary>
public sealed class PangoLeaseCandidateReservation
{
    public PangoLeaseCandidateReservation(string resource, int capacity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resource);

        if (capacity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be greater than zero.");
        }

        Resource = resource;
        Capacity = capacity;
    }

    public string Resource { get; }

    public int Capacity { get; }
}
