namespace Starling;

/// <summary>Provides random values for stochastic strategies and enables deterministic tests.</summary>
public interface IRandomSource
{
    int NextInt32(int maxExclusive);

    long NextInt64(long maxExclusive);
}
