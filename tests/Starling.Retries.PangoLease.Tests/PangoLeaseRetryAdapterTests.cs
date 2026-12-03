using Microsoft.Extensions.DependencyInjection;
using PangoLease.DependencyInjection;
using Starling.DependencyInjection;
using Starling.PangoLease;
using Starling.Retries;
using Starling.Strategies;

namespace Starling.Retries.PangoLease.Tests;

public sealed class PangoLeaseRetryAdapterTests
{
    [Fact]
    public void Builder_requires_pango_provider_and_starling_pango_adapter()
    {
        var noProvider = new ServiceCollection();
        var noProviderException = Assert.Throws<InvalidOperationException>(() => noProvider.AddStarling().WithRetries(retries => retries.UsePangoLease()));
        Assert.Contains("IPangoLeaseProvider", noProviderException.Message, StringComparison.Ordinal);

        var noAdapter = new ServiceCollection();
        noAdapter.AddPangoLeaseLocal();
        var noAdapterException = Assert.Throws<InvalidOperationException>(() => noAdapter.AddStarling().WithRetries(retries => retries.UsePangoLease()));
        Assert.Contains("UsePangoLease()", noAdapterException.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Selector_owns_the_pango_reservation_and_reports_a_controlled_no_target()
    {
        var services = new ServiceCollection();
        services.AddPangoLeaseLocal();
        services.AddStarling()
            .UsePangoLease()
            .WithRetries(retries => retries.UsePangoLease())
            .AddProfile<Profile, Context, string>()
            .UseCandidateResolver<Resolver>()
            .UsePangoLeaseReservationResolver<Profile, Context, string, ReservationResolver>()
            .UseStrategy<RoundRobinStrategy<Context, string>>();

        using var provider = services.BuildServiceProvider();
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<IRetryCandidateSelector<Profile, Context, string>>();
        var second = secondScope.ServiceProvider.GetRequiredService<IRetryCandidateSelector<Profile, Context, string>>();

        await using var selected = await first.SelectAsync(new Context("slot"));
        await using var unavailable = await second.SelectAsync(new Context("slot"));

        Assert.True(selected.HasTarget);
        Assert.NotNull(selected.FencingToken);
        Assert.False(unavailable.HasTarget);
    }

    private sealed class Profile;

    private sealed record Context(string Scope);

    private sealed class Resolver : ICandidateResolver<Profile, Context, string>
    {
        public ValueTask<CandidateSet<string>> ResolveAsync(Context context, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(new CandidateSet<string>(context.Scope, [new Candidate<string>("one", "One")]));
    }

    private sealed class ReservationResolver : IPangoLeaseCandidateReservationResolver<Profile, Context, string>
    {
        public PangoLeaseCandidateReservation Resolve(Context context, string scope, Candidate<string> candidate) =>
            new($"{scope}:{candidate.Id}", 1);
    }
}
