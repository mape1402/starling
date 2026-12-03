using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Starling.Retries.Internal;

namespace Starling.Retries;

internal sealed class StarlingRetryBuilder(IServiceCollection services) : IStarlingRetryBuilder
{
    public IServiceCollection Services { get; } = services;

    public IStarlingRetryBuilder UseInMemory()
    {
        RemoveAll(typeof(IStarlingRetryStore<,>));
        Services.AddSingleton(typeof(IStarlingRetryStore<,>), typeof(InMemoryRetryStore<,>));
        return this;
    }

    public IStarlingRetryBuilder ConfigureWorker(Action<RetryWorkerOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        var options = Services
            .Where(static descriptor => descriptor.ServiceType == typeof(RetryWorkerOptions))
            .Select(static descriptor => descriptor.ImplementationInstance)
            .OfType<RetryWorkerOptions>()
            .Single();
        configure(options);
        options.Validate();
        return this;
    }

    private void RemoveAll(Type serviceType)
    {
        for (var index = Services.Count - 1; index >= 0; index--)
        {
            if (Services[index].ServiceType == serviceType)
            {
                Services.RemoveAt(index);
            }
        }
    }
}
