using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Starling.Retries.Internal;

internal sealed class StarlingRetryWorker<TProfile, TContext, TCandidate>(
    IServiceScopeFactory scopeFactory,
    IStarlingRetryWakeSignal wakeSignal,
    RetryWorkerOptions options,
    TimeProvider timeProvider)
    : BackgroundService
{
    private static readonly string ProfileId = typeof(TProfile).FullName!;
    private readonly string _workerId = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        options.Validate();

        while (!stoppingToken.IsCancellationRequested)
        {
            if (!await TryProcessOneAsync(stoppingToken).ConfigureAwait(false))
            {
                await wakeSignal.WaitAsync(options.IdleDelay, stoppingToken).ConfigureAwait(false);
            }
        }
    }

    internal async ValueTask<bool> TryProcessOneAsync(CancellationToken stoppingToken)
    {
        var scope = scopeFactory.CreateAsyncScope();
        bool processed;

        try
        {
            processed = await ProcessScopeAsync(scope.ServiceProvider, stoppingToken).ConfigureAwait(false);
        }
        catch
        {
            await scope.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await scope.DisposeAsync().ConfigureAwait(false);
        return processed;
    }

    private async ValueTask<bool> ProcessScopeAsync(IServiceProvider services, CancellationToken stoppingToken)
    {
        var store = services.GetRequiredService<IStarlingRetryStore<TProfile, TContext>>();
        var now = timeProvider.GetUtcNow();
        var claim = await store.TryClaimDueAsync(_workerId, now, options.ClaimLeaseDuration, stoppingToken).ConfigureAwait(false);
        if (claim is null)
        {
            return false;
        }

        var telemetry = services.GetRequiredService<RetryTelemetryPublisher>();
        var policy = services.GetRequiredService<IRetryPolicy<TProfile, TContext>>();
        await telemetry.PublishAsync(ProfileId, claim.Work.Id, claim.Work.Attempt, RetryTelemetryOutcome.Claimed, null, stoppingToken).ConfigureAwait(false);

        try
        {
            return await ProcessClaimAsync(services, store, claim, policy, telemetry, stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            if (stoppingToken.IsCancellationRequested)
            {
                throw;
            }

            return await HandleFailureAsync(store, claim, policy, new RetryFailure(RetryFailureKind.ReservationLost, exception.Message), telemetry, stoppingToken).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            return await HandleFailureAsync(store, claim, policy, new RetryFailure(RetryFailureKind.HandlerThrew, exception.Message), telemetry, stoppingToken).ConfigureAwait(false);
        }
    }

    private async ValueTask<bool> ProcessClaimAsync(
        IServiceProvider services,
        IStarlingRetryStore<TProfile, TContext> store,
        RetryClaim<TContext> claim,
        IRetryPolicy<TProfile, TContext> policy,
        RetryTelemetryPublisher telemetry,
        CancellationToken stoppingToken)
    {
        var selector = services.GetRequiredService<IRetryCandidateSelector<TProfile, TContext, TCandidate>>();
        var selection = await selector.SelectAsync(claim.Work.Context, stoppingToken).ConfigureAwait(false);
        bool processed;

        try
        {
            processed = await ProcessSelectionAsync(services, store, claim, policy, telemetry, selection, stoppingToken).ConfigureAwait(false);
        }
        catch
        {
            await selection.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        await selection.DisposeAsync().ConfigureAwait(false);
        return processed;
    }

    private async ValueTask<bool> ProcessSelectionAsync(
        IServiceProvider services,
        IStarlingRetryStore<TProfile, TContext> store,
        RetryClaim<TContext> claim,
        IRetryPolicy<TProfile, TContext> policy,
        RetryTelemetryPublisher telemetry,
        RetryCandidateSelection<TCandidate> selection,
        CancellationToken stoppingToken)
    {
        if (!selection.HasTarget)
        {
            await ApplyFailureAsync(store, claim, policy, new RetryFailure(RetryFailureKind.NoTarget, selection.Result.Reason ?? "No candidate was selected."), telemetry, stoppingToken).ConfigureAwait(false);
            return true;
        }

        using var linkedCancellation = selection.LostToken.CanBeCanceled
            ? CancellationTokenSource.CreateLinkedTokenSource(stoppingToken, selection.LostToken)
            : null;
        var executionCancellation = linkedCancellation?.Token ?? stoppingToken;
        var handler = services.GetRequiredService<IStarlingRetryHandler<TProfile, TContext, TCandidate>>();
        var execution = await handler.ExecuteAsync(
            new RetryExecutionContext<TProfile, TContext, TCandidate>(claim.Work, selection.Target!, selection.FencingToken, selection.LostToken),
            executionCancellation).ConfigureAwait(false);
        ArgumentNullException.ThrowIfNull(execution);

        // A handler may choose not to observe the reservation token. Never
        // commit a successful operation after the capacity authority has
        // already revoked that reservation.
        if (selection.LostToken.IsCancellationRequested)
        {
            await ApplyFailureAsync(
                store,
                claim,
                policy,
                new RetryFailure(RetryFailureKind.ReservationLost, "The candidate reservation was lost during execution."),
                telemetry,
                stoppingToken).ConfigureAwait(false);
            return true;
        }

        if (execution.Status == RetryExecutionStatus.Succeeded)
        {
            await store.CompleteAsync(claim, stoppingToken).ConfigureAwait(false);
            await telemetry.PublishAsync(ProfileId, claim.Work.Id, claim.Work.Attempt, RetryTelemetryOutcome.Succeeded, null, stoppingToken).ConfigureAwait(false);
            return true;
        }

        if (execution.Status == RetryExecutionStatus.RetryableFailure)
        {
            await ApplyFailureAsync(store, claim, policy, new RetryFailure(RetryFailureKind.HandlerReturnedRetryable, execution.Reason ?? "The retry handler requested another attempt."), telemetry, stoppingToken).ConfigureAwait(false);
            return true;
        }

        await store.DeadLetterAsync(claim, new RetryDeadLetter<TContext>(claim.Work, execution.Reason ?? "The retry handler reported a terminal failure.", timeProvider.GetUtcNow()), stoppingToken).ConfigureAwait(false);
        await telemetry.PublishAsync(ProfileId, claim.Work.Id, claim.Work.Attempt, RetryTelemetryOutcome.DeadLettered, execution.Reason, stoppingToken).ConfigureAwait(false);
        return true;
    }

    private async ValueTask<bool> HandleFailureAsync(
        IStarlingRetryStore<TProfile, TContext> store,
        RetryClaim<TContext> claim,
        IRetryPolicy<TProfile, TContext> policy,
        RetryFailure failure,
        RetryTelemetryPublisher telemetry,
        CancellationToken cancellationToken)
    {
        await ApplyFailureAsync(store, claim, policy, failure, telemetry, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async ValueTask ApplyFailureAsync(
        IStarlingRetryStore<TProfile, TContext> store,
        RetryClaim<TContext> claim,
        IRetryPolicy<TProfile, TContext> policy,
        RetryFailure failure,
        RetryTelemetryPublisher telemetry,
        CancellationToken cancellationToken)
    {
        var decision = policy.Decide(claim.Work, failure, timeProvider.GetUtcNow())
            ?? throw new InvalidOperationException($"The retry policy for profile '{ProfileId}' returned null.");

        switch (decision)
        {
            case RetryRescheduleDecision reschedule:
                var next = claim.Work with
                {
                    Attempt = checked(claim.Work.Attempt + 1),
                    AvailableAt = reschedule.AvailableAt,
                    LastFailure = failure.Reason
                };
                await store.RescheduleAsync(claim, next, cancellationToken).ConfigureAwait(false);
                await telemetry.PublishAsync(ProfileId, claim.Work.Id, next.Attempt, RetryTelemetryOutcome.Rescheduled, failure.Reason, cancellationToken).ConfigureAwait(false);
                wakeSignal.Pulse();
                break;
            case RetryDeadLetterDecision deadLetter:
                await store.DeadLetterAsync(claim, new RetryDeadLetter<TContext>(claim.Work, deadLetter.Reason, timeProvider.GetUtcNow()), cancellationToken).ConfigureAwait(false);
                await telemetry.PublishAsync(ProfileId, claim.Work.Id, claim.Work.Attempt, RetryTelemetryOutcome.DeadLettered, deadLetter.Reason, cancellationToken).ConfigureAwait(false);
                break;
            default:
                throw new InvalidOperationException($"Unknown retry policy decision '{decision.GetType().FullName}'.");
        }
    }
}
