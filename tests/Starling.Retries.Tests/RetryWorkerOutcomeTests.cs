using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.Reflection;
using Starling.DependencyInjection;
using Starling.Retries.Internal;
using Starling.Strategies;

namespace Starling.Retries.Tests;

public sealed class RetryWorkerOutcomeTests
{
    [Fact]
    public async Task Worker_reschedules_a_retryable_handler_result_and_dead_letters_a_terminal_result()
    {
        await using var succeeding = CreateProvider<SucceedingHandler, ReschedulePolicy>();
        await EnqueueAsync(succeeding, "succeeded");
        var succeedingWorker = GetWorker(succeeding);
        Assert.True(await succeedingWorker.TryProcessOneAsync(CancellationToken.None));
        Assert.False(await succeedingWorker.TryProcessOneAsync(CancellationToken.None));

        await using var retryable = CreateProvider<RetryableHandler, ReschedulePolicy>();
        await EnqueueAsync(retryable, "retryable");
        var retryableWorker = GetWorker(retryable);
        Assert.True(await retryableWorker.TryProcessOneAsync(CancellationToken.None));

        await using var terminal = CreateProvider<TerminalHandler, ReschedulePolicy>();
        await EnqueueAsync(terminal, "terminal");
        var terminalWorker = GetWorker(terminal);
        Assert.True(await terminalWorker.TryProcessOneAsync(CancellationToken.None));
        Assert.False(await terminalWorker.TryProcessOneAsync(CancellationToken.None));

        await using var synchronousTerminal = CreateProvider<TerminalHandler, ReschedulePolicy>(useAsyncTelemetry: false);
        await EnqueueAsync(synchronousTerminal, "terminal-sync");
        Assert.True(await GetWorker(synchronousTerminal).TryProcessOneAsync(CancellationToken.None));

        await using var asynchronousTerminal = CreateProvider<AsyncTerminalHandler, ReschedulePolicy>();
        await EnqueueAsync(asynchronousTerminal, "terminal-async");
        Assert.True(await GetWorker(asynchronousTerminal).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_reschedules_handler_exceptions_and_reservation_cancellation()
    {
        await using var throwing = CreateProvider<ThrowingHandler, ReschedulePolicy>();
        await EnqueueAsync(throwing, "throwing");
        Assert.True(await GetWorker(throwing).TryProcessOneAsync(CancellationToken.None));

        await using var synchronousThrowing = CreateProvider<ThrowingHandler, ReschedulePolicy>(useAsyncTelemetry: false);
        await EnqueueAsync(synchronousThrowing, "throwing-sync");
        Assert.True(await GetWorker(synchronousThrowing).TryProcessOneAsync(CancellationToken.None));

        await using var asynchronousThrowing = CreateProvider<AsyncThrowingHandler, ReschedulePolicy>();
        await EnqueueAsync(asynchronousThrowing, "throwing-async");
        Assert.True(await GetWorker(asynchronousThrowing).TryProcessOneAsync(CancellationToken.None));

        await using var canceled = CreateProvider<CanceledHandler, ReschedulePolicy>();
        await EnqueueAsync(canceled, "canceled");
        Assert.True(await GetWorker(canceled).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_dead_letters_when_the_policy_says_the_failure_is_terminal()
    {
        await using var provider = CreateProvider<RetryableHandler, DeadLetterPolicy>();
        await EnqueueAsync(provider, "dead-letter");
        var worker = GetWorker(provider);

        Assert.True(await worker.TryProcessOneAsync(CancellationToken.None));
        Assert.False(await worker.TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_rejects_unknown_handler_and_policy_outcomes()
    {
        await using var unknownStatus = CreateProvider<UnknownStatusHandler, ReschedulePolicy>();
        await EnqueueAsync(unknownStatus, "unknown-status");
        Assert.True(await GetWorker(unknownStatus).TryProcessOneAsync(CancellationToken.None));

        await using var unknownPolicy = CreateProvider<RetryableHandler, UnknownDecisionPolicy>();
        await EnqueueAsync(unknownPolicy, "unknown-policy");
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await GetWorker(unknownPolicy).TryProcessOneAsync(CancellationToken.None));

        await using var nullPolicy = CreateProvider<RetryableHandler, NullPolicy>();
        await EnqueueAsync(nullPolicy, "null-policy");
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await GetWorker(nullPolicy).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_links_a_reservation_lost_token_when_the_selector_provides_one()
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .WithRetries(retries => retries.AddTelemetrySink<AsyncTelemetrySink>())
            .AddProfile<Profile, Context, string>()
            .UseCandidateResolver<Resolver>()
            .UseStrategy<RoundRobinStrategy<Context, string>>()
            .EnableRetries(retries => retries
                .UseHandler<SucceedingHandler>()
                .UsePolicy<ReschedulePolicy>());
        var selector = services.Last(descriptor => descriptor.ServiceType == typeof(IRetryCandidateSelector<,,>));
        services.Remove(selector);
        services.AddScoped<IRetryCandidateSelector<Profile, Context, string>, ReservationSelector>();

        await using var provider = services.BuildServiceProvider();
        await EnqueueAsync(provider, "reservation");
        Assert.True(await GetWorker(provider).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_does_not_commit_success_after_a_reservation_was_already_lost()
    {
        await using var provider = CreateSelectorProvider<AlreadyLostSelector, SucceedingHandler, ReschedulePolicy>();
        await EnqueueAsync(provider, "already-lost");

        Assert.True(await GetWorker(provider).TryProcessOneAsync(CancellationToken.None));
        Assert.False(await GetWorker(provider).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_supplies_fallback_reasons_when_handlers_or_no_target_selection_omit_them()
    {
        await using var retryable = CreateProvider<NullReasonRetryableHandler, ReschedulePolicy>();
        await EnqueueAsync(retryable, "retryable-fallback");
        Assert.True(await GetWorker(retryable).TryProcessOneAsync(CancellationToken.None));

        await using var terminal = CreateProvider<NullReasonTerminalHandler, ReschedulePolicy>();
        await EnqueueAsync(terminal, "terminal-fallback");
        Assert.True(await GetWorker(terminal).TryProcessOneAsync(CancellationToken.None));

        await using var noTarget = CreateSelectorProvider<NoReasonSelector, RetryableHandler, ReschedulePolicy>();
        await EnqueueAsync(noTarget, "no-target-fallback");
        Assert.True(await GetWorker(noTarget).TryProcessOneAsync(CancellationToken.None));

        await using var terminalReservation = CreateSelectorProvider<ReservationSelector, TerminalHandler, ReschedulePolicy>(useAsyncStore: true);
        await EnqueueAsync(terminalReservation, "terminal-reservation");
        Assert.True(await GetWorker(terminalReservation).TryProcessOneAsync(CancellationToken.None));

        await using var throwingReservation = CreateSelectorProvider<ReservationSelector, ThrowingHandler, ReschedulePolicy>(useAsyncStore: true);
        await EnqueueAsync(throwingReservation, "throwing-reservation");
        Assert.True(await GetWorker(throwingReservation).TryProcessOneAsync(CancellationToken.None));

        await using var disposalFailure = CreateSelectorProvider<ThrowingDisposeSelector, TerminalHandler, ReschedulePolicy>();
        await EnqueueAsync(disposalFailure, "dispose-failure");
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await GetWorker(disposalFailure).TryProcessOneAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Worker_propagates_stopping_cancellation_after_it_has_claimed_work()
    {
        CancelingSelector.Reset();
        await using var provider = CreateSelectorProvider<CancelingSelector, SucceedingHandler, ReschedulePolicy>();
        await EnqueueAsync(provider, "cancelled-stopping");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await GetWorker(provider).TryProcessOneAsync(CancelingSelector.Token));
    }

    [Fact]
    public async Task Worker_stops_cleanly_when_no_work_is_available()
    {
        await using var provider = CreateProvider<SucceedingHandler, ReschedulePolicy>();
        var worker = GetWorker(provider);

        await worker.StartAsync(CancellationToken.None);
        await worker.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Worker_exits_immediately_when_started_with_a_cancelled_stopping_token()
    {
        await using var provider = CreateProvider<SucceedingHandler, ReschedulePolicy>();
        var worker = GetWorker(provider);
        var method = typeof(StarlingRetryWorker<Profile, Context, string>).GetMethod("ExecuteAsync", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await ((Task)method.Invoke(worker, [cancellation.Token])!);
    }

    private static async ValueTask EnqueueAsync(ServiceProvider provider, string id)
    {
        await using var scope = provider.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IStarlingRetryDispatcher<Profile, Context>>();
        await dispatcher.EnqueueAsync(new Context(id), id);
    }

    private static StarlingRetryWorker<Profile, Context, string> GetWorker(ServiceProvider provider) =>
        Assert.IsType<StarlingRetryWorker<Profile, Context, string>>(Assert.Single(provider.GetServices<IHostedService>()));

    private static ServiceProvider CreateProvider<THandler, TPolicy>(bool useAsyncTelemetry = true)
        where THandler : class, IStarlingRetryHandler<Profile, Context, string>
        where TPolicy : class, IRetryPolicy<Profile, Context>
    {
        var services = new ServiceCollection();
        var starling = services.AddStarling();
        if (useAsyncTelemetry)
        {
            starling.WithRetries(retries => retries
                .ConfigureWorker(options => options.IdleDelay = TimeSpan.FromMilliseconds(5))
                .AddTelemetrySink<AsyncTelemetrySink>());
        }
        else
        {
            starling.WithRetries(retries => retries.ConfigureWorker(options => options.IdleDelay = TimeSpan.FromMilliseconds(5)));
        }

        starling
            .AddProfile<Profile, Context, string>()
            .UseCandidateResolver<Resolver>()
            .UseStrategy<RoundRobinStrategy<Context, string>>()
            .EnableRetries(retries => retries
                .UseHandler<THandler>()
                .UsePolicy<TPolicy>());
        return services.BuildServiceProvider();
    }

    private static ServiceProvider CreateSelectorProvider<TSelector, THandler, TPolicy>(bool useAsyncStore = false)
        where TSelector : class, IRetryCandidateSelector<Profile, Context, string>
        where THandler : class, IStarlingRetryHandler<Profile, Context, string>
        where TPolicy : class, IRetryPolicy<Profile, Context>
    {
        var services = new ServiceCollection();
        services.AddStarling()
            .WithRetries(retries => retries.AddTelemetrySink<AsyncTelemetrySink>())
            .AddProfile<Profile, Context, string>()
            .UseCandidateResolver<Resolver>()
            .UseStrategy<RoundRobinStrategy<Context, string>>()
            .EnableRetries(retries => retries
                .UseHandler<THandler>()
                .UsePolicy<TPolicy>());
        services.Remove(services.Last(descriptor => descriptor.ServiceType == typeof(IRetryCandidateSelector<,,>)));
        services.AddScoped<IRetryCandidateSelector<Profile, Context, string>, TSelector>();
        if (useAsyncStore)
        {
            services.AddSingleton<IStarlingRetryStore<Profile, Context>, AsyncRetryStore>();
        }

        return services.BuildServiceProvider();
    }

    private sealed class Profile;

    private sealed record Context(string Id);

    private sealed class Resolver : ICandidateResolver<Profile, Context, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(Context context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<string>("scope", [new Candidate<string>("one", "One")]));
    }

    private sealed class SucceedingHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(RetryExecutionResult.Succeeded());
    }

    private sealed class RetryableHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(RetryExecutionResult.Retryable("transient"));
    }

    private sealed class TerminalHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(RetryExecutionResult.Terminal("invalid payload"));
    }

    private sealed class AsyncTerminalHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public async ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return RetryExecutionResult.Terminal("invalid payload");
        }
    }

    private sealed class ThrowingHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromException<RetryExecutionResult>(new InvalidOperationException("downstream failed"));
    }

    private sealed class AsyncThrowingHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public async ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            throw new InvalidOperationException("downstream failed");
        }
    }

    private sealed class CanceledHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromCanceled<RetryExecutionResult>(new CancellationToken(true));
    }

    private sealed class UnknownStatusHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default)
        {
            var constructor = typeof(RetryExecutionResult).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(RetryExecutionStatus), typeof(string)], null)
                ?? throw new MissingMethodException();
            return ValueTask.FromResult((RetryExecutionResult)constructor.Invoke([(RetryExecutionStatus)42, null]));
        }
    }

    private sealed class NullReasonRetryableHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(CreateResult(RetryExecutionStatus.RetryableFailure, null));
    }

    private sealed class NullReasonTerminalHandler : IStarlingRetryHandler<Profile, Context, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<Profile, Context, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(CreateResult(RetryExecutionStatus.TerminalFailure, null));
    }

    private sealed class ReservationSelector : IRetryCandidateSelector<Profile, Context, string>
    {
        private readonly CancellationTokenSource _lost = new();

        public ValueTask<RetryCandidateSelection<string>> SelectAsync(Context context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new RetryCandidateSelection<string>(
                SelectionResult<string>.Selected(new Candidate<string>("one", "One"), "test"),
                new AsyncReservation(),
                8,
                _lost.Token));
    }

    private sealed class AlreadyLostSelector : IRetryCandidateSelector<Profile, Context, string>
    {
        public ValueTask<RetryCandidateSelection<string>> SelectAsync(Context context, CancellationToken cancellationToken = default)
        {
            using var lost = new CancellationTokenSource();
            lost.Cancel();
            return ValueTask.FromResult(new RetryCandidateSelection<string>(
                SelectionResult<string>.Selected(new Candidate<string>("one", "One"), "test"),
                new AsyncReservation(),
                8,
                lost.Token));
        }
    }

    private sealed class NoReasonSelector : IRetryCandidateSelector<Profile, Context, string>
    {
        public ValueTask<RetryCandidateSelection<string>> SelectAsync(Context context, CancellationToken cancellationToken = default)
        {
            var constructor = typeof(SelectionResult<string>).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(Candidate<string>), typeof(string), typeof(string)], null)
                ?? throw new MissingMethodException();
            var result = (SelectionResult<string>)constructor.Invoke([null, "test", null]);
            return ValueTask.FromResult(new RetryCandidateSelection<string>(result));
        }
    }

    private sealed class CancelingSelector : IRetryCandidateSelector<Profile, Context, string>
    {
        private static CancellationTokenSource? _source;

        public static CancellationToken Token => (_source ?? throw new InvalidOperationException("Selector was not reset.")).Token;

        public static void Reset()
        {
            _source?.Dispose();
            _source = new CancellationTokenSource();
        }

        public ValueTask<RetryCandidateSelection<string>> SelectAsync(Context context, CancellationToken cancellationToken = default)
        {
            var source = _source ?? throw new InvalidOperationException("Selector was not reset.");
            source.Cancel();
            return ValueTask.FromCanceled<RetryCandidateSelection<string>>(source.Token);
        }
    }

    private sealed class ThrowingDisposeSelector : IRetryCandidateSelector<Profile, Context, string>
    {
        public ValueTask<RetryCandidateSelection<string>> SelectAsync(Context context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new RetryCandidateSelection<string>(
                SelectionResult<string>.Selected(new Candidate<string>("one", "One"), "test"),
                new ThrowingReservation(),
                9));
    }

    private sealed class ReschedulePolicy : IRetryPolicy<Profile, Context>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<Context> work, RetryFailure failure, DateTimeOffset now) =>
            RetryPolicyDecision.Reschedule(now.AddMinutes(1));
    }

    private sealed class DeadLetterPolicy : IRetryPolicy<Profile, Context>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<Context> work, RetryFailure failure, DateTimeOffset now) =>
            RetryPolicyDecision.DeadLetter("out of attempts");
    }

    private sealed class UnknownDecisionPolicy : IRetryPolicy<Profile, Context>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<Context> work, RetryFailure failure, DateTimeOffset now) => new UnknownDecision();
    }

    private sealed class NullPolicy : IRetryPolicy<Profile, Context>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<Context> work, RetryFailure failure, DateTimeOffset now) => null!;
    }

    private sealed record UnknownDecision : RetryPolicyDecision;

    private sealed class AsyncReservation : IAsyncDisposable
    {
        public async ValueTask DisposeAsync() => await Task.Yield();
    }

    private sealed class ThrowingReservation : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => ValueTask.FromException(new InvalidOperationException("Dispose failed."));
    }

    private sealed class AsyncTelemetrySink : IStarlingRetryTelemetrySink
    {
        public async ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default) => await Task.Yield();
    }

    private sealed class AsyncRetryStore : IStarlingRetryStore<Profile, Context>
    {
        private readonly InMemoryRetryStore<Profile, Context> _inner = new();

        public async ValueTask<RetryScheduleResult> ScheduleAsync(RetryWorkItem<Context> work, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return await _inner.ScheduleAsync(work, cancellationToken);
        }

        public async ValueTask<RetryClaim<Context>?> TryClaimDueAsync(string workerId, DateTimeOffset now, TimeSpan leaseDuration, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return await _inner.TryClaimDueAsync(workerId, now, leaseDuration, cancellationToken);
        }

        public async ValueTask CompleteAsync(RetryClaim<Context> claim, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            await _inner.CompleteAsync(claim, cancellationToken);
        }

        public async ValueTask RescheduleAsync(RetryClaim<Context> claim, RetryWorkItem<Context> next, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            await _inner.RescheduleAsync(claim, next, cancellationToken);
        }

        public async ValueTask DeadLetterAsync(RetryClaim<Context> claim, RetryDeadLetter<Context> deadLetter, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            await _inner.DeadLetterAsync(claim, deadLetter, cancellationToken);
        }
    }

    private static RetryExecutionResult CreateResult(RetryExecutionStatus status, string? reason)
    {
        var constructor = typeof(RetryExecutionResult).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(RetryExecutionStatus), typeof(string)], null)
            ?? throw new MissingMethodException();
        return (RetryExecutionResult)constructor.Invoke([status, reason]);
    }
}
