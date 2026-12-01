namespace Starling.DependencyInjection;

/// <summary>Bundles profile registrations that can be reused by multiple host processes.</summary>
public interface IStarlingModule
{
    void Configure(IStarlingBuilder builder);
}
