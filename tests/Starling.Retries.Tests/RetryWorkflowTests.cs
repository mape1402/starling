using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Starling.DependencyInjection;
using Starling.Retries.Internal;
using Starling.Retries;
using Starling.Strategies;

namespace Starling.Retries.Tests;

public sealed class RetryWorkflowTests
{
    [Fact]
    public async Task No_target_work_is_rescheduled_then_completed_when_a_candidate_returns()
    {
        var services = CreateServices();
        await using var provider = services.BuildServiceProvider();
        var worker = Assert.Single(provider.GetServices<IHostedService>());
        await worker.StartAsync(CancellationToken.None);

        try
        {
            var result = provider.GetRequiredService<ExecutionProbe>();
            var roster = provider.GetRequiredService<RetryRoster>();
            await using (var scope = provider.CreateAsyncScope())
            {
                var dispatcher = scope.ServiceProvider.GetRequiredService<IStarlingRetryDispatcher<RetryProfile, RetryTicket>>();
                var first = await dispatcher.EnqueueAsync(new RetryTicket("T-1"), "ticket:T-1");
                var duplicate = await dispatcher.EnqueueAsync(new RetryTicket("T-1"), "ticket:T-1");
                Assert.True(first.IsNew);
                Assert.False(duplicate.IsNew);
                Assert.Equal(first.RetryId, duplicate.RetryId);
            }

            await result.Rescheduled.Task.WaitAsync(TimeSpan.FromSeconds(3));
            roster.Open();
            var assignment = await result.Assigned.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.StartsWith("T-1:primary:", assignment, StringComparison.Ordinal);

            var telemetry = Assert.IsType<TelemetryProbe>(Assert.Single(provider.GetServices<IStarlingRetryTelemetrySink>())).Items;
            Assert.Contains(telemetry, static item => item.Outcome == RetryTelemetryOutcome.Scheduled);
            Assert.Contains(telemetry, static item => item.Outcome == RetryTelemetryOutcome.Rescheduled);
            Assert.Contains(telemetry, static item => item.Outcome == RetryTelemetryOutcome.Succeeded);
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Enable_retries_requires_primary_retry_registration_and_a_handler()
    {
        var withoutRetries = new ServiceCollection();
        var missingRegistration = Assert.Throws<InvalidOperationException>(() => withoutRetries.AddStarling()
            .AddProfile<RetryProfile, RetryTicket, string>()
            .EnableRetries(static _ => { }));
        Assert.Contains("WithRetries", missingRegistration.Message, StringComparison.Ordinal);

        var missingHandler = new ServiceCollection();
        var exception = Assert.Throws<InvalidOperationException>(() => missingHandler.AddStarling()
            .WithRetries()
            .AddProfile<RetryProfile, RetryTicket, string>()
            .EnableRetries(static _ => { }));
        Assert.Contains("IStarlingRetryHandler", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Retry_profile_builder_replaces_prior_handler_policy_and_serializer_registrations()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ExecutionProbe>();
        services.AddStarling()
            .WithRetries()
            .AddProfile<RetryProfile, RetryTicket, string>()
            .EnableRetries(retries => retries
                .UseHandler<FirstHandler>()
                .UseHandler<RetryHandler>()
                .UsePolicy<FirstPolicy>()
                .UsePolicy<ImmediatePolicy>()
                .UsePayloadSerializer<FirstSerializer>()
                .UsePayloadSerializer<TestSerializer>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        Assert.IsType<RetryHandler>(scope.ServiceProvider.GetRequiredService<IStarlingRetryHandler<RetryProfile, RetryTicket, string>>());
        Assert.IsType<ImmediatePolicy>(scope.ServiceProvider.GetRequiredService<IRetryPolicy<RetryProfile, RetryTicket>>());
        Assert.IsType<TestSerializer>(scope.ServiceProvider.GetRequiredService<IRetryPayloadSerializer<RetryProfile, RetryTicket>>());
    }

    [Fact]
    public void Retry_configuration_validates_options_and_can_restore_the_in_memory_store()
    {
        var services = new ServiceCollection();
        var builder = services.AddStarling().WithRetries(retries => retries
            .UseInMemory()
            .ConfigureWorker(options =>
            {
                options.IdleDelay = TimeSpan.FromMilliseconds(5);
                options.ClaimLeaseDuration = TimeSpan.FromMilliseconds(10);
            }));

        Assert.Same(services, builder.Services);
        var retryBuilder = Assert.IsAssignableFrom<IStarlingRetryBuilder>(new TestRetryBuilder(services));
        Assert.Throws<InvalidOperationException>(() => retryBuilder.ConfigureWorker(options => options.IdleDelay = TimeSpan.Zero));
    }

    [Fact]
    public void Telemetry_publisher_can_resolve_a_scoped_sink_without_a_captive_dependency()
    {
        var services = new ServiceCollection();
        services.AddStarling().WithRetries(retries => retries.AddTelemetrySink<ScopedTelemetrySink>(ServiceLifetime.Scoped));

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        using var scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<RetryTelemetryPublisher>());
    }

    [Fact]
    public void Retry_profile_builder_requires_a_service_collection()
    {
        Assert.Throws<ArgumentNullException>(() => new StarlingRetryProfileBuilder<RetryProfile, RetryTicket, string>(null!));
    }

    private static ServiceCollection CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<RetryRoster>();
        services.AddSingleton<ExecutionProbe>();
        services.AddStarling()
            .WithRetries(retries => retries
                .ConfigureWorker(options =>
                {
                    options.IdleDelay = TimeSpan.FromMilliseconds(10);
                    options.ClaimLeaseDuration = TimeSpan.FromSeconds(2);
                })
                .AddTelemetrySink<TelemetryProbe>())
            .AddProfile<RetryProfile, RetryTicket, string>()
            .UseCandidateResolver<RetryResolver>()
            .UseStrategy<RoundRobinStrategy<RetryTicket, string>>()
            .EnableRetries(retries => retries
                .UseHandler<RetryHandler>()
                .UsePolicy<ImmediatePolicy>()
                .UsePayloadSerializer<TestSerializer>());
        return services;
    }

    private sealed class RetryProfile;

    private sealed record RetryTicket(string Id);

    private sealed class RetryRoster
    {
        private int _open;

        public void Open() => Interlocked.Exchange(ref _open, 1);

        public bool IsOpen => Volatile.Read(ref _open) == 1;
    }

    private sealed class RetryResolver(RetryRoster roster) : ICandidateResolver<RetryProfile, RetryTicket, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(RetryTicket context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<string>("retry", roster.IsOpen ? [new Candidate<string>("primary", "Primary")] : []));
    }

    private sealed class RetryHandler(ExecutionProbe probe) : IStarlingRetryHandler<RetryProfile, RetryTicket, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<RetryProfile, RetryTicket, string> context, CancellationToken cancellationToken = default)
        {
            probe.Assigned.TrySetResult($"{context.Context.Id}:{context.Target.Id}:{context.Work.Attempt}");
            return ValueTask.FromResult(RetryExecutionResult.Succeeded());
        }
    }

    private sealed class FirstHandler : IStarlingRetryHandler<RetryProfile, RetryTicket, string>
    {
        public ValueTask<RetryExecutionResult> ExecuteAsync(RetryExecutionContext<RetryProfile, RetryTicket, string> context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(RetryExecutionResult.Succeeded());
    }

    private sealed class ExecutionProbe
    {
        public TaskCompletionSource<string> Assigned { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<RetryTelemetry> Rescheduled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class ImmediatePolicy : IRetryPolicy<RetryProfile, RetryTicket>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<RetryTicket> work, RetryFailure failure, DateTimeOffset now) =>
            RetryPolicyDecision.Reschedule(now.AddMilliseconds(10));
    }

    private sealed class FirstPolicy : IRetryPolicy<RetryProfile, RetryTicket>
    {
        public RetryPolicyDecision Decide(RetryWorkItem<RetryTicket> work, RetryFailure failure, DateTimeOffset now) => RetryPolicyDecision.DeadLetter("unused");
    }

    private sealed class TestSerializer : IRetryPayloadSerializer<RetryProfile, RetryTicket>
    {
        public string Serialize(RetryTicket context) => context.Id;

        public RetryTicket Deserialize(string payload) => new(payload);
    }

    private sealed class FirstSerializer : IRetryPayloadSerializer<RetryProfile, RetryTicket>
    {
        public string Serialize(RetryTicket context) => context.Id;

        public RetryTicket Deserialize(string payload) => new(payload);
    }

    private sealed class ScopedTelemetrySink : IStarlingRetryTelemetrySink
    {
        public ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private sealed class TelemetryProbe(ExecutionProbe probe) : IStarlingRetryTelemetrySink
    {
        private readonly List<RetryTelemetry> _items = [];

        public IReadOnlyList<RetryTelemetry> Items => _items;

        public ValueTask TrackAsync(RetryTelemetry telemetry, CancellationToken cancellationToken = default)
        {
            lock (_items)
            {
                _items.Add(telemetry);
            }

            if (telemetry.Outcome == RetryTelemetryOutcome.Rescheduled)
            {
                probe.Rescheduled.TrySetResult(telemetry);
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class TestRetryBuilder(IServiceCollection services) : IStarlingRetryBuilder
    {
        public IServiceCollection Services { get; } = services;

        public IStarlingRetryBuilder UseInMemory() => this;

        public IStarlingRetryBuilder ConfigureWorker(Action<RetryWorkerOptions> configure)
        {
            var options = new RetryWorkerOptions();
            configure(options);
            options.Validate();
            return this;
        }
    }
}
