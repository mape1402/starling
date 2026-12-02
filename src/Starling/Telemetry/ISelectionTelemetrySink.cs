namespace Starling;

/// <summary>Receives completed selection attempts without coupling Starling to a telemetry provider.</summary>
public interface ISelectionTelemetrySink<TContext, TCandidate>
{
    ValueTask TrackAsync(SelectionTelemetry<TContext, TCandidate> telemetry, CancellationToken cancellationToken = default);
}
