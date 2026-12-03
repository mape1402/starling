namespace Starling.DependencyInjection;

/// <summary>Executes a profile selection while exposing its resolved candidate scope.</summary>
/// <remarks>
/// This contract is intended for optional adapters that need to retry a selection after a candidate-specific concern,
/// such as distributed capacity, rejects the selected candidate.
/// </remarks>
public interface IProfileSelectionExecutor<TProfile, TContext, TCandidate>
{
    ValueTask<ProfileSelection<TCandidate>> SelectWithExclusionsAsync(
        TContext context,
        IReadOnlySet<string>? excludedCandidateIds = null,
        CancellationToken cancellationToken = default);
}
