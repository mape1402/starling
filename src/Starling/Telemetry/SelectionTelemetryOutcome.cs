namespace Starling;

/// <summary>Describes how a selection attempt completed.</summary>
public enum SelectionTelemetryOutcome
{
    Selected,
    NoTarget,
    Faulted,
    Cancelled
}
