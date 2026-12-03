namespace Starling.DependencyInjection;

/// <summary>Represents a profile selection together with the resolved candidate-set scope.</summary>
public sealed class ProfileSelection<TCandidate>
{
    public ProfileSelection(SelectionResult<TCandidate> result, string scope)
    {
        Result = result ?? throw new ArgumentNullException(nameof(result));
        ArgumentException.ThrowIfNullOrWhiteSpace(scope);
        Scope = scope;
    }

    public SelectionResult<TCandidate> Result { get; }

    public string Scope { get; }
}
