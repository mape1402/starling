using System.Reflection;
using Starling.PangoLease;

namespace Starling.PangoLease.Tests;

public sealed class PangoLeaseModelsTests
{
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Candidate_reservation_requires_a_resource(string resource)
    {
        Assert.Throws<ArgumentException>(() => new PangoLeaseCandidateReservation(resource, 1));
    }

    [Fact]
    public void Candidate_reservation_requires_positive_capacity()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => new PangoLeaseCandidateReservation("workers", 0));

        Assert.Equal("capacity", exception.ParamName);
    }

    [Fact]
    public void Candidate_reservation_exposes_its_resource_and_capacity()
    {
        var reservation = new PangoLeaseCandidateReservation("workers", 3);

        Assert.Equal("workers", reservation.Resource);
        Assert.Equal(3, reservation.Capacity);
    }

    [Fact]
    public async Task Reserved_selection_exposes_and_releases_its_lease()
    {
        var lease = CreateLease(fencingToken: 42);
        var selection = PangoLeaseSelection<string>.Reserved(
            SelectionResult<string>.Selected(new Candidate<string>("alpha", "Alpha"), "round-robin"),
            lease.Connection);

        Assert.True(selection.HasTarget);
        Assert.Equal("alpha", selection.Target!.Id);
        Assert.Same(lease.Connection, selection.Lease);
        Assert.Equal(42, selection.FencingToken);
        Assert.False(selection.LostToken.CanBeCanceled);

        await selection.DisposeAsync();

        Assert.True(lease.Proxy.DisposeCalled);
    }

    [Fact]
    public async Task No_target_selection_has_no_lease()
    {
        var selection = PangoLeaseSelection<string>.NoTarget(SelectionResult<string>.NoTarget("round-robin", "No candidate."));

        Assert.False(selection.HasTarget);
        Assert.Null(selection.Target);
        Assert.Null(selection.Lease);
        Assert.Null(selection.FencingToken);
        Assert.False(selection.LostToken.CanBeCanceled);

        await selection.DisposeAsync();
    }

    [Fact]
    public void Selection_factories_reject_invalid_result_and_lease_combinations()
    {
        var selected = SelectionResult<string>.Selected(new Candidate<string>("alpha", "Alpha"), "round-robin");
        var noTarget = SelectionResult<string>.NoTarget("round-robin", "No candidate.");
        var lease = CreateLease();

        Assert.Throws<ArgumentNullException>(() => PangoLeaseSelection<string>.Reserved(null!, lease.Connection));
        Assert.Throws<ArgumentNullException>(() => PangoLeaseSelection<string>.Reserved(selected, null!));
        Assert.Throws<ArgumentException>(() => PangoLeaseSelection<string>.Reserved(noTarget, lease.Connection));
        Assert.Throws<ArgumentNullException>(() => PangoLeaseSelection<string>.NoTarget(null!));
        Assert.Throws<ArgumentException>(() => PangoLeaseSelection<string>.NoTarget(selected));
    }

    internal static (global::PangoLease.IPangoLease Connection, LeaseProxy Proxy) CreateLease(long fencingToken = 1)
    {
        var connection = DispatchProxy.Create<global::PangoLease.IPangoLease, LeaseProxy>();
        var proxy = (LeaseProxy)(object)connection;
        proxy.FencingToken = fencingToken;
        return (connection, proxy);
    }

    internal class LeaseProxy : DispatchProxy
    {
        public bool DisposeCalled { get; private set; }

        public long FencingToken { get; set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => targetMethod?.Name switch
        {
            "get_Resource" => "tests:lease",
            "get_IsHeld" => true,
            "get_FencingToken" => FencingToken,
            "get_LostToken" => CancellationToken.None,
            "DisposeAsync" => Dispose(),
            "RenewAsync" or "ReleaseAsync" => ValueTask.CompletedTask,
            _ => throw new NotSupportedException(targetMethod?.Name)
        };

        private ValueTask Dispose()
        {
            DisposeCalled = true;
            return ValueTask.CompletedTask;
        }
    }
}
