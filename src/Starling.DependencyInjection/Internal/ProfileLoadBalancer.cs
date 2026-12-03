namespace Starling.DependencyInjection.Internal;

internal sealed class ProfileLoadBalancer<TProfile, TContext, TCandidate>
    : ILoadBalancer<TProfile, TContext, TCandidate>, IProfileSelectionExecutor<TProfile, TContext, TCandidate>
{
    private readonly ICandidateResolver<TProfile, TContext, TCandidate> _candidateResolver;
    private readonly IReadOnlyList<IProfileCandidateEligibility<TProfile, TContext, TCandidate>> _eligibilities;
    private readonly IProfileCandidateWeightResolver<TProfile, TContext, TCandidate> _weightResolver;
    private readonly IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate> _priorityResolver;
    private readonly IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate> _metricsResolver;
    private readonly IProfileSelectionKeyResolver<TProfile, TContext, TCandidate> _selectionKeyResolver;
    private readonly IReadOnlyList<IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>> _telemetrySinks;
    private readonly ISelectionStrategyResolver<TProfile, TContext, TCandidate> _strategyResolver;
    private readonly string _profileId;

    public ProfileLoadBalancer(
        ICandidateResolver<TProfile, TContext, TCandidate> candidateResolver,
        IEnumerable<IProfileCandidateEligibility<TProfile, TContext, TCandidate>> eligibilities,
        IProfileCandidateWeightResolver<TProfile, TContext, TCandidate> weightResolver,
        IProfileCandidatePriorityResolver<TProfile, TContext, TCandidate> priorityResolver,
        IProfileCandidateMetricsResolver<TProfile, TContext, TCandidate> metricsResolver,
        IProfileSelectionKeyResolver<TProfile, TContext, TCandidate> selectionKeyResolver,
        IEnumerable<IProfileSelectionTelemetrySink<TProfile, TContext, TCandidate>> telemetrySinks,
        ISelectionStrategyResolver<TProfile, TContext, TCandidate> strategyResolver)
    {
        _candidateResolver = candidateResolver ?? throw new ArgumentNullException(nameof(candidateResolver));
        _eligibilities = Array.AsReadOnly((eligibilities ?? throw new ArgumentNullException(nameof(eligibilities))).ToArray());
        _weightResolver = weightResolver ?? throw new ArgumentNullException(nameof(weightResolver));
        _priorityResolver = priorityResolver ?? throw new ArgumentNullException(nameof(priorityResolver));
        _metricsResolver = metricsResolver ?? throw new ArgumentNullException(nameof(metricsResolver));
        _selectionKeyResolver = selectionKeyResolver ?? throw new ArgumentNullException(nameof(selectionKeyResolver));
        _telemetrySinks = Array.AsReadOnly((telemetrySinks ?? throw new ArgumentNullException(nameof(telemetrySinks))).ToArray());
        _strategyResolver = strategyResolver ?? throw new ArgumentNullException(nameof(strategyResolver));
        _profileId = typeof(TProfile).FullName!;
    }

    public async ValueTask<SelectionResult<TCandidate>> SelectAsync(TContext context, CancellationToken cancellationToken = default)
    {
        var selection = await SelectWithExclusionsAsync(context, excludedCandidateIds: null, cancellationToken).ConfigureAwait(false);
        return selection.Result;
    }

    public async ValueTask<ProfileSelection<TCandidate>> SelectWithExclusionsAsync(
        TContext context,
        IReadOnlySet<string>? excludedCandidateIds = null,
        CancellationToken cancellationToken = default)
    {
        var candidateSet = await _candidateResolver.ResolveAsync(context, cancellationToken).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(candidateSet);

        var strategy = _strategyResolver.Resolve(context, candidateSet)
            ?? throw new InvalidOperationException($"The strategy resolver for profile '{_profileId}' returned null.");
        var selectionKey = _selectionKeyResolver.Resolve(context, candidateSet);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectionKey);

        var eligibilityAdapters = _eligibilities
            .Select(static eligibility => (ICandidateEligibility<TContext, TCandidate>)new EligibilityAdapter<TProfile, TContext, TCandidate>(eligibility))
            .ToList();

        if (excludedCandidateIds is { Count: > 0 })
        {
            eligibilityAdapters.Add(new ExcludedCandidateEligibility<TContext, TCandidate>(excludedCandidateIds));
        }

        var pipeline = new SelectionPipeline<TContext, TCandidate>(
            strategy,
            eligibilityAdapters,
            new WeightResolverAdapter<TProfile, TContext, TCandidate>(_weightResolver),
            new PriorityResolverAdapter<TProfile, TContext, TCandidate>(_priorityResolver),
            new MetricsResolverAdapter<TProfile, TContext, TCandidate>(_metricsResolver),
            _telemetrySinks.Select(static telemetrySink => new TelemetrySinkAdapter<TProfile, TContext, TCandidate>(telemetrySink)));

        var result = await pipeline.SelectAsync(new SelectionRequest<TContext, TCandidate>(_profileId, context, candidateSet, selectionKey), cancellationToken).ConfigureAwait(false);
        return new ProfileSelection<TCandidate>(result, candidateSet.Scope);
    }

    private sealed class EligibilityAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidateEligibility<TAdapterProfile, TAdapterContext, TAdapterCandidate> eligibility)
        : ICandidateEligibility<TAdapterContext, TAdapterCandidate>
    {
        public bool IsEligible(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => eligibility.IsEligible(context, candidate);
    }

    private sealed class ExcludedCandidateEligibility<TAdapterContext, TAdapterCandidate>(IReadOnlySet<string> excludedCandidateIds)
        : ICandidateEligibility<TAdapterContext, TAdapterCandidate>
    {
        public bool IsEligible(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => !excludedCandidateIds.Contains(candidate.Id);
    }

    private sealed class WeightResolverAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidateWeightResolver<TAdapterProfile, TAdapterContext, TAdapterCandidate> weightResolver)
        : ICandidateWeightResolver<TAdapterContext, TAdapterCandidate>
    {
        public int GetWeight(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => weightResolver.GetWeight(context, candidate);
    }

    private sealed class PriorityResolverAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidatePriorityResolver<TAdapterProfile, TAdapterContext, TAdapterCandidate> priorityResolver)
        : ICandidatePriorityResolver<TAdapterContext, TAdapterCandidate>
    {
        public int GetPriority(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => priorityResolver.GetPriority(context, candidate);
    }

    private sealed class MetricsResolverAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileCandidateMetricsResolver<TAdapterProfile, TAdapterContext, TAdapterCandidate> metricsResolver)
        : ICandidateMetricsResolver<TAdapterContext, TAdapterCandidate>
    {
        public CandidateMetrics GetMetrics(TAdapterContext context, Candidate<TAdapterCandidate> candidate) => metricsResolver.GetMetrics(context, candidate);
    }

    private sealed class TelemetrySinkAdapter<TAdapterProfile, TAdapterContext, TAdapterCandidate>(IProfileSelectionTelemetrySink<TAdapterProfile, TAdapterContext, TAdapterCandidate> telemetrySink)
        : ISelectionTelemetrySink<TAdapterContext, TAdapterCandidate>
    {
        public ValueTask TrackAsync(SelectionTelemetry<TAdapterContext, TAdapterCandidate> telemetry, CancellationToken cancellationToken = default) =>
            telemetrySink.TrackAsync(telemetry, cancellationToken);
    }
}
