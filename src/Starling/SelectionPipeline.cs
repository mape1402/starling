using System.Security.Cryptography;
using System.Text;

namespace Starling;

/// <summary>Evaluates candidates and delegates the resulting snapshot to a strategy.</summary>
public sealed class SelectionPipeline<TContext, TCandidate>
{
    private readonly ISelectionStrategy<TContext, TCandidate> _strategy;
    private readonly IReadOnlyList<ICandidateEligibility<TContext, TCandidate>> _eligibilities;
    private readonly ICandidateWeightResolver<TContext, TCandidate> _weightResolver;
    private readonly ICandidatePriorityResolver<TContext, TCandidate> _priorityResolver;
    private readonly ICandidateMetricsResolver<TContext, TCandidate> _metricsResolver;

    public SelectionPipeline(
        ISelectionStrategy<TContext, TCandidate> strategy,
        IEnumerable<ICandidateEligibility<TContext, TCandidate>>? eligibilities = null,
        ICandidateWeightResolver<TContext, TCandidate>? weightResolver = null,
        ICandidatePriorityResolver<TContext, TCandidate>? priorityResolver = null,
        ICandidateMetricsResolver<TContext, TCandidate>? metricsResolver = null)
    {
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        _eligibilities = Array.AsReadOnly((eligibilities ?? Array.Empty<ICandidateEligibility<TContext, TCandidate>>()).ToArray());
        _weightResolver = weightResolver ?? new BaseCandidateWeightResolver<TContext, TCandidate>();
        _priorityResolver = priorityResolver ?? new BaseCandidatePriorityResolver<TContext, TCandidate>();
        _metricsResolver = metricsResolver ?? new EmptyCandidateMetricsResolver<TContext, TCandidate>();
    }

    public ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionRequest<TContext, TCandidate> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        var evaluated = new List<EvaluatedCandidate<TCandidate>>(request.CandidateSet.Candidates.Count);
        var candidateIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var candidate in request.CandidateSet.Candidates)
        {
            if (!candidateIds.Add(candidate.Id))
            {
                throw new InvalidOperationException($"Candidate set '{request.CandidateSet.Scope}' contains the duplicate candidate id '{candidate.Id}'.");
            }

            if (_eligibilities.Any(eligibility => !eligibility.IsEligible(request.Context, candidate)))
            {
                continue;
            }

            var effectiveWeight = _weightResolver.GetWeight(request.Context, candidate);
            var effectivePriority = _priorityResolver.GetPriority(request.Context, candidate);
            var metrics = _metricsResolver.GetMetrics(request.Context, candidate);
            ArgumentNullException.ThrowIfNull(metrics);
            evaluated.Add(new EvaluatedCandidate<TCandidate>(candidate, effectiveWeight, effectivePriority, metrics));
        }

        if (evaluated.Count == 0)
        {
            return ValueTask.FromResult(SelectionResult<TCandidate>.NoTarget(_strategy.Name, "No eligible candidates were available."));
        }

        evaluated.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Candidate.Id, right.Candidate.Id));
        var context = new SelectionContext<TContext, TCandidate>(request, Array.AsReadOnly(evaluated.ToArray()), CreateSnapshotId(evaluated));

        return _strategy.SelectAsync(context, cancellationToken);
    }

    private static string CreateSnapshotId(IEnumerable<EvaluatedCandidate<TCandidate>> candidates)
    {
        var builder = new StringBuilder();

        foreach (var candidate in candidates)
        {
            builder.Append(candidate.Candidate.Id.Length)
                .Append(':')
                .Append(candidate.Candidate.Id)
                .Append(';');
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private sealed class BaseCandidateWeightResolver<TRequest, TTarget> : ICandidateWeightResolver<TRequest, TTarget>
    {
        public int GetWeight(TRequest context, Candidate<TTarget> candidate) => candidate.BaseWeight;
    }

    private sealed class BaseCandidatePriorityResolver<TRequest, TTarget> : ICandidatePriorityResolver<TRequest, TTarget>
    {
        public int GetPriority(TRequest context, Candidate<TTarget> candidate) => candidate.BasePriority;
    }

    private sealed class EmptyCandidateMetricsResolver<TRequest, TTarget> : ICandidateMetricsResolver<TRequest, TTarget>
    {
        public CandidateMetrics GetMetrics(TRequest context, Candidate<TTarget> candidate) => CandidateMetrics.Empty;
    }
}
