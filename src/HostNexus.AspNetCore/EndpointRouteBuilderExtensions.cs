using System;
using HostNexus.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HostNexus.AspNetCore;

/// <summary>
/// Extension methods for mapping HostNexus module endpoints.
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    /// <summary>
    /// Maps endpoints for all enabled modules that implement <see cref="IEndpointContributor"/>.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The endpoint route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapHostNexusModules(this IEndpointRouteBuilder endpoints)
    {
        if (endpoints == null)
        {
            throw new ArgumentNullException(nameof(endpoints));
        }

        var registry = endpoints.ServiceProvider.GetService<IModuleRegistry>();
        if (registry == null)
        {
            throw new InvalidOperationException("HostNexus has not been registered. Call AddHostNexus first.");
        }

        // Get module instances via IModuleInstanceProvider (from HostNexus.Hosting)
        var providerType = Type.GetType("HostNexus.Hosting.IModuleInstanceProvider, HostNexus.Hosting");
        if (providerType == null)
        {
            throw new InvalidOperationException("IModuleInstanceProvider not found. Ensure HostNexus.Hosting is referenced.");
        }

        var provider = endpoints.ServiceProvider.GetService(providerType);
        if (provider == null)
        {
            throw new InvalidOperationException("Module instance provider not registered. Call AddHostNexus first.");
        }

        // Get all module instances and invoke IEndpointContributor.MapEndpoints on each
        var getAllMethod = providerType.GetMethod("GetAllInstances");
        if (getAllMethod == null)
        {
            throw new InvalidOperationException("IModuleInstanceProvider.GetAllInstances method not found.");
        }

        var modules = getAllMethod.Invoke(provider, null) as IEnumerable<object>;
        if (modules != null)
        {
            foreach (var module in modules)
            {
                if (module is IEndpointContributor contributor)
                {
                    contributor.MapEndpoints(endpoints);
                }
            }
        }

        return endpoints;
    }

    /// <summary>
    /// Maps a diagnostics endpoint that returns module status information.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <param name="pattern">The route pattern (default: "/hostnexus/status").</param>
    /// <returns>The endpoint route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapHostNexusDiagnostics(this IEndpointRouteBuilder endpoints, string pattern = "/hostnexus/status")
    {
        if (endpoints == null)
        {
            throw new ArgumentNullException(nameof(endpoints));
        }

        endpoints.MapGet(pattern, (IModuleRegistry registry) =>
        {
            var modules = registry.GetModules()
                .Select(id => new
                {
                    Id = id.Id,
                    State = registry.GetState(id).ToString(),
                    Mode = registry.GetHostingMode(id).ToString(),
                    Version = registry.GetDescriptor(id)?.Version.ToString()
                })
                .ToList();

            return Results.Ok(new { Modules = modules });
        });

        return endpoints;
    }
}
