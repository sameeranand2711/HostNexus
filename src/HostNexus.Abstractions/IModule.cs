using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HostNexus.Abstractions;

/// <summary>
/// Defines the contract for a module that can be registered with HostNexus.
/// </summary>
public interface IModule
{
    /// <summary>
    /// Gets the module descriptor.
    /// </summary>
    ModuleDescriptor Descriptor { get; }

    /// <summary>
    /// Registers module services with the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    void ConfigureServices(IServiceCollection services, IConfiguration configuration);
}
