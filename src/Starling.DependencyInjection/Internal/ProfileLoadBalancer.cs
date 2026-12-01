namespace Starling.DependencyInjection.Internal;

internal sealed class ProfileLoadBalancer<TProfile, TContext, TCandidate> : ILoadBalancer<TProfile, TContext, TCandidate>
{
    private readonly ICandidateResolver<TProfile, TContext, TCandidate> _candidateResolver;
    private readonly IReadOnlyList<IProfileCandidateEligibility<TProfile, TContext, TCandidate>> _eligibilities;
    private readonly IProfileCandidateWeightResolver<TProfile, TContext, TCandidate> _weightResolver;
    private readonly ISelectionStrategyResolver<TProfile, TContext, TCandidate> _strategyResolver;
    private readonly string _profileId;

    public ProfileLoadBalancer(
        ICandidateResolver<TProfile, TContext, TCandidate> candidateResolver,
        IEnumerable<IProfileCandidateEligibility<TProfile, TContext, TCandidate>> eligibilities,
        IProfileCandidateWeightResolver<TProfile, TContext, TCandidate> weightResolver,
        ISelectionStrategyResolver<TProfile, TContext, TCandidate> strategyResolver)
    {
        _candidateResolver = candidateResolver ?? throw new ArgumentNullException(nameof(candidateResolver));
        _eligibilities = Array.AsReadOnly((eligibilities ?? throw new ArgumentNullException(nameof(eligibilities))).ToArray());
        _weightResolver = weightResolver ?? throw new ArgumentNullException(nameof(weightResolver));
        _strategyResolver = strategyResolver ?? throw new ArgumentNullException(nameof(strategyResolver));
        _profileId = typeof(TProfile).FullName ?? typeof(TProfile).Name;
    }

    public async ValueTask<SelectionResult<TCandidate>> SelectAsync(TContext context, CancellationToken cancellationToken = default)
    {
        var candidateSet = await _candidateResolver.ResolveAsync(context, cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(candidateSet);

        var strategy = _strategyResolver.Resolve(context, candidateSet)
            ?? throw new InvalidOperationException($"The strategy resolver for profile '{_profileId}' returned null.");

        var pipeline = new SelectionPipeline<TContext, TCandidate>(
            strategy,
            _eligibilities.Select(static eligibility => new EligibilityAdapter<TProfile, TContext, TCandidate>(eligibility)),
            new WeightResolverAdapter<TProfile, TContext, TCandidate>(_weightResolver));

        return await pipeline.SelectAsync(new SelectionRequest<TContext, TCandidate>(_profileId, context, candidateSet), cancellationToken).ConfigureAwait(false);
    }

    private sealed class EligibilityAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidateEligibility<TAdapterProfile, TAdapterContext, TAdapterCandidate> eligibility)
        : ICandidateEligibility<TAdapterContext, TAdapterCandidate>
    {
        public bool IsEligible(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => eligibility.IsEligible(context, candidate);
    }

    private sealed class WeightResolverAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidateWeightResolver<TAdapterProfile, TAdapterContext, TAdapterCandidate> weightResolver)
        : ICandidateWeightResolver<TAdapterContext, TAdapterCandidate>
    {
        public int GetWeight(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => weightResolver.GetWeight(context, candidate);
    }
}
