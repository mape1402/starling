using System.Reflection;
using CrowCast;
using CrowCast.Membership;
using CrowCast.Messaging;
using Starling.CrowCast;
using Starling.CrowCast.Internal;
using Starling.DependencyInjection;

namespace Starling.CrowCast.Tests;

public sealed class StarlingCrowCastAdapterTests
{
    [Theory]
    [InlineData("", "team:support")]
    [InlineData(" ", "team:support")]
    [InlineData("profile", "")]
    [InlineData("profile", " ")]
    public void Invalidation_requires_a_profile_and_scope(string profileId, string scope)
    {
        Assert.Throws<ArgumentException>(() => new StarlingCandidateSetInvalidated(profileId, scope));
    }

    [Fact]
    public void Invalidation_sets_the_current_timestamp()
    {
        var before = DateTimeOffset.UtcNow;
        var invalidation = new StarlingCandidateSetInvalidated("profile", "team:support");
        var after = DateTimeOffset.UtcNow;

        Assert.Equal("profile", invalidation.ProfileId);
        Assert.Equal("team:support", invalidation.Scope);
        Assert.InRange(invalidation.OccurredAt, before, after);
    }

    [Fact]
    public async Task Publisher_sends_the_invalidation_to_every_peer()
    {
        var crowCast = CrowCastProxy.Create();
        var publisher = new CrowCastCandidateSetInvalidationPublisher(crowCast.Connection);
        var invalidation = new StarlingCandidateSetInvalidated("profile", "team:support");

        await publisher.PublishAsync(invalidation);

        Assert.Same(invalidation, crowCast.Proxy.Published);
    }

    [Fact]
    public async Task Publisher_rejects_a_null_invalidation()
    {
        var publisher = new CrowCastCandidateSetInvalidationPublisher(CrowCastProxy.Create().Connection);

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await publisher.PublishAsync(null!));
    }

    [Fact]
    public async Task Handler_fans_out_to_all_registered_handlers_in_order()
    {
        var calls = new List<string>();
        var handler = new CandidateSetInvalidationMessageHandler(
        [
            new RecordingHandler("first", calls),
            new RecordingHandler("second", calls)
        ]);
        var message = new StarlingCandidateSetInvalidated("profile", "team:support");

        await handler.HandleAsync(CreateContext(message), CancellationToken.None);

        Assert.Equal(["first", "second"], calls);
    }

    [Fact]
    public async Task Handler_rejects_a_null_context()
    {
        var handler = new CandidateSetInvalidationMessageHandler([]);

        await Assert.ThrowsAsync<ArgumentNullException>(async () => await handler.HandleAsync(null!, CancellationToken.None));
    }

    [Fact]
    public void Crow_cast_extensions_reject_a_null_builder()
    {
        Assert.Throws<ArgumentNullException>(() => StarlingCrowCastBuilderExtensions.AddStarlingMessages(null!));
        Assert.Throws<ArgumentNullException>(() => StarlingCrowCastServiceCollectionExtensions.UseCrowCast(null!));
    }

    private static CrowCastMessageContext<StarlingCandidateSetInvalidated> CreateContext(StarlingCandidateSetInvalidated message)
    {
        var node = new CrowCastNodeIdentity(new CrowCastNodeId(Guid.NewGuid()), new CrowCastNodeGeneration(Guid.NewGuid()));
        var rawMessage = new CrowCastMessage(
            new CrowCastMessageId(Guid.NewGuid()),
            StarlingCrowCastBuilderExtensions.CandidateSetInvalidatedMessageType,
            ReadOnlyMemory<byte>.Empty,
            DateTimeOffset.UtcNow,
            new Dictionary<string, string>(),
            node);

        return new CrowCastMessageContext<StarlingCandidateSetInvalidated>(message, rawMessage, DateTimeOffset.UtcNow, CrowCastProxy.Create().Connection);
    }

    private sealed class RecordingHandler(string name, List<string> calls) : IStarlingCandidateSetInvalidationHandler
    {
        public ValueTask HandleAsync(StarlingCandidateSetInvalidated invalidation, CancellationToken cancellationToken = default)
        {
            calls.Add(name);
            return ValueTask.CompletedTask;
        }
    }

    private class CrowCastProxy : DispatchProxy
    {
        public StarlingCandidateSetInvalidated? Published { get; private set; }

        public static (ICrowCast Connection, CrowCastProxy Proxy) Create()
        {
            var connection = DispatchProxy.Create<ICrowCast, CrowCastProxy>();
            return (connection, (CrowCastProxy)(object)connection);
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod?.Name == "PublishToAllAsync")
            {
                Published = args![0] as StarlingCandidateSetInvalidated;
                return ValueTask.CompletedTask;
            }

            throw new NotSupportedException(targetMethod?.Name);
        }
    }
}
