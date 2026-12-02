namespace Starling.DependencyInjection;

/// <summary>Receives selection telemetry for one strongly typed profile.</summary>
public interface IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>
{
    ValueTask TrackAsync(SelectionTelemetry<TContext, TCandidate> telemetry, CancellationToken cancellationToken = default);
}
