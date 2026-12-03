using Microsoft.Extensions.DependencyInjection;
using Starling.DependencyInjection;

namespace Starling.DependencyInjection.Tests;

public sealed class ProfileSelectionTests
{
    [Fact]
    public void Constructor_rejects_a_null_result()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new ProfileSelection<string>(null!, "team:support"));

        Assert.Equal("result", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_rejects_an_empty_scope(string scope)
    {
        var result = SelectionResult<string>.NoTarget("round-robin", "No candidates were eligible.");

        Assert.Throws<ArgumentException>(() => new ProfileSelection<string>(result, scope));
    }

    [Fact]
    public void Profile_builder_exposes_its_service_collection_for_adapter_extensions()
    {
        var services = new ServiceCollection();
        var profile = services.AddStarling().AddProfile<Profile, Context, Candidate>();

        Assert.Same(services, profile.Services);
    }

    private sealed class Profile;

    private sealed class Context;

    private sealed class Candidate;
}
