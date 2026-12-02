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
    private readonly IReadOnlyList<ISelectionTelemetrySink<TContext, TCandidate>> _telemetrySinks;
    private readonly TimeProvider _timeProvider;

    public SelectionPipeline(
        ISelectionStrategy<TContext, TCandidate> strategy,
        IEnumerable<ICandidateEligibility<TContext, TCandidate>>? eligibilities = null,
        ICandidateWeightResolver<TContext, TCandidate>? weightResolver = null,
        ICandidatePriorityResolver<TContext, TCandidate>? priorityResolver = null,
        ICandidateMetricsResolver<TContext, TCandidate>? metricsResolver = null,
        IEnumerable<ISelectionTelemetrySink<TContext, TCandidate>>? telemetrySinks = null,
        TimeProvider? timeProvider = null)
    {
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        _eligibilities = Array.AsReadOnly((eligibilities ?? Array.Empty<ICandidateEligibility<TContext, TCandidate>>()).ToArray());
        _weightResolver = weightResolver ?? new BaseCandidateWeightResolver<TContext, TCandidate>();
        _priorityResolver = priorityResolver ?? new BaseCandidatePriorityResolver<TContext, TCandidate>();
        _metricsResolver = metricsResolver ?? new EmptyCandidateMetricsResolver<TContext, TCandidate>();
        _telemetrySinks = Array.AsReadOnly((telemetrySinks ?? Array.Empty<ISelectionTelemetrySink<TContext, TCandidate>>()).ToArray());
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async ValueTask<SelectionResult<TCandidate>> SelectAsync(SelectionRequest<TContext, TCandidate> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var startedTimestamp = _telemetrySinks.Count == 0 ? 0 : _timeProvider.GetTimestamp();
        var evaluated = new List<EvaluatedCandidate<TCandidate>>(request.CandidateSet.Candidates.Count);
        string? snapshotId = null;

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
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
                var noTarget = SelectionResult<TCandidate>.NoTarget(_strategy.Name, "No eligible candidates were available.");
                await PublishAsync(request, evaluated, null, noTarget, SelectionTelemetryOutcome.NoTarget, null, startedTimestamp).ConfigureAwait(false);
                return noTarget;
            }

            evaluated.Sort(static (left, right) => StringComparer.Ordinal.Compare(left.Candidate.Id, right.Candidate.Id));
            snapshotId = CreateSnapshotId(evaluated);
            var context = new SelectionContext<TContext, TCandidate>(request, Array.AsReadOnly(evaluated.ToArray()), snapshotId);
            var result = await _strategy.SelectAsync(context, cancellationToken).ConfigureAwait(false);
            ArgumentNullException.ThrowIfNull(result);

            var outcome = result.HasTarget ? SelectionTelemetryOutcome.Selected : SelectionTelemetryOutcome.NoTarget;
            await PublishAsync(request, evaluated, snapshotId, result, outcome, null, startedTimestamp).ConfigureAwait(false);
            return result;
        }
        catch (Exception exception)
        {
            var outcome = exception is OperationCanceledException && cancellationToken.IsCancellationRequested
                ? SelectionTelemetryOutcome.Cancelled
                : SelectionTelemetryOutcome.Faulted;
            await PublishAsync(request, evaluated, snapshotId, null, outcome, exception, startedTimestamp).ConfigureAwait(false);
            throw;
        }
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

    private async ValueTask PublishAsync(
        SelectionRequest<TContext, TCandidate> request,
        IReadOnlyList<EvaluatedCandidate<TCandidate>> evaluated,
        string? snapshotId,
        SelectionResult<TCandidate>? result,
        SelectionTelemetryOutcome outcome,
        Exception? exception,
        long startedTimestamp)
    {
        if (_telemetrySinks.Count == 0)
        {
            return;
        }

        var telemetry = new SelectionTelemetry<TContext, TCandidate>(
            request,
            Array.AsReadOnly(evaluated.ToArray()),
            snapshotId,
            _strategy.Name,
            outcome,
            result,
            exception,
            _timeProvider.GetUtcNow(),
            _timeProvider.GetElapsedTime(startedTimestamp));

        foreach (var telemetrySink in _telemetrySinks)
        {
            try
            {
                await telemetrySink.TrackAsync(telemetry).ConfigureAwait(false);
            }
            catch
            {
                // Telemetry failures must never change a selection result.
            }
        }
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
