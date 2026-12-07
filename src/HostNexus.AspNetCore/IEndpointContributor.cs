using HostNexus.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace HostNexus.AspNetCore;

/// <summary>
/// Defines the contract for a module that can contribute endpoints.
/// </summary>
public interface IEndpointContributor
{
    /// <summary>
    /// Maps the module's endpoints to the provided route builder.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
