namespace HostNexus.Abstractions;

/// <summary>
/// Defines the contract for probing remote module availability.
/// </summary>
public interface IRemoteAvailabilityProbe
{
    /// <summary>
    /// Probes whether the remote module is available.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if available; otherwise, false.</returns>
    Task<bool> ProbeAsync(CancellationToken cancellationToken = default);
}
