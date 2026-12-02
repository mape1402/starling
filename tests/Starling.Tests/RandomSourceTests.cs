namespace Starling.Tests;

public sealed class RandomSourceTests
{
    [Fact]
    public void System_random_source_generates_values_in_the_requested_ranges()
    {
        var source = new SystemRandomSource(new Random(42));

        Assert.InRange(source.NextInt32(3), 0, 2);
        Assert.InRange(source.NextInt64(5), 0, 4);
    }

    [Fact]
    public void System_random_source_can_use_the_shared_generator()
    {
        var source = new SystemRandomSource();

        Assert.InRange(source.NextInt32(2), 0, 1);
    }

    [Fact]
    public void System_random_source_rejects_a_null_random_generator()
    {
        Assert.Throws<ArgumentNullException>(() => new SystemRandomSource(null!));
    }
}
