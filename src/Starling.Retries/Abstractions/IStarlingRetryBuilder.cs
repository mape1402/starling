using Microsoft.Extensions.DependencyInjection;

namespace Starling.Retries;

/// <summary>Configures Starling retry infrastructure without owning external provider configuration.</summary>
public interface IStarlingRetryBuilder
{
    IServiceCollection Services { get; }

    IStarlingRetryBuilder UseInMemory();

    IStarlingRetryBuilder ConfigureWorker(Action<RetryWorkerOptions> configure);
}
