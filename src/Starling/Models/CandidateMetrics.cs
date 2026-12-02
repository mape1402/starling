namespace Starling;

/// <summary>Describes application-owned observations that load-aware strategies may use.</summary>
public sealed class CandidateMetrics
{
    public static CandidateMetrics Empty { get; } = new();

    public CandidateMetrics(int activeAssignments = 0, double load = 0, double latencyMilliseconds = 0, double errorRate = 0)
    {
        if (activeAssignments < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activeAssignments), activeAssignments, "The active assignment count cannot be negative.");
        }

        ValidateNonNegativeFinite(load, nameof(load));
        ValidateNonNegativeFinite(latencyMilliseconds, nameof(latencyMilliseconds));

        if (!double.IsFinite(errorRate) || errorRate < 0 || errorRate > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(errorRate), errorRate, "The error rate must be finite and between zero and one.");
        }

        ActiveAssignments = activeAssignments;
        Load = load;
        LatencyMilliseconds = latencyMilliseconds;
        ErrorRate = errorRate;
    }

    /// <summary>Gets the number of application-defined in-flight assignments.</summary>
    public int ActiveAssignments { get; }

    /// <summary>Gets a non-negative application-defined load unit.</summary>
    public double Load { get; }

    /// <summary>Gets the observed latency in milliseconds.</summary>
    public double LatencyMilliseconds { get; }

    /// <summary>Gets the observed failure ratio in the inclusive range from zero to one.</summary>
    public double ErrorRate { get; }

    private static void ValidateNonNegativeFinite(double value, string parameterName)
    {
        if (!double.IsFinite(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(parameterName, value, "The metric must be finite and non-negative.");
        }
    }
}
