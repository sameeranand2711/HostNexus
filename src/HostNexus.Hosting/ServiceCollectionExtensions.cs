using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HostNexus.Hosting;

/// <summary>
/// Extension methods for registering HostNexus with the service collection.
/// </summary>
public static class ServiceCollectionExtensions
{
    private const string HostNexusMarkerKey = "__HostNexusRegistered";

    /// <summary>
    /// Adds HostNexus module composition and lifecycle management.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="configure">Module registration action.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddHostNexus(
        this IServiceCollection services,
        IConfiguration configuration,
        Action<HostNexusBuilder> configure)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        if (configuration == null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        if (configure == null)
        {
            throw new ArgumentNullException(nameof(configure));
        }

        // Check if HostNexus is already registered in this specific service collection
        // Use a marker service to track registration per collection
        if (services.Any(d => d.ServiceType == typeof(HostNexusMarker)))
        {
            throw new InvalidOperationException("HostNexus has already been registered in this service collection.");
        }

        // Capture original descriptors to enable full rollback on failure
        // This handles Replace, RemoveAll, and insertion operations, not just appends
        var originalDescriptors = new List<ServiceDescriptor>(services);

        var builder = new HostNexusBuilder(services, configuration);

        try
        {
            configure(builder);
            builder.Build();

            // Only add marker after successful registration
            services.AddSingleton<HostNexusMarker>();
        }
        catch
        {
            // Rollback: restore original service collection state
            // This handles all mutations (append, replace, remove, insert)
            services.Clear();
            foreach (var descriptor in originalDescriptors)
            {
                services.Add(descriptor);
            }

            throw;
        }

        return services;
    }

    /// <summary>
    /// Internal marker type to track HostNexus registration per service collection.
    /// </summary>
    private sealed class HostNexusMarker { }
}
