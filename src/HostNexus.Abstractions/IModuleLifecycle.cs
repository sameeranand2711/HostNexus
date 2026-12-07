namespace HostNexus.Abstractions;

/// <summary>
/// Defines the contract for module lifecycle management.
/// </summary>
public interface IModuleLifecycle
{
    /// <summary>
    /// Initializes the module. Called before startup, in dependency order.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts the module and brings it to a ready state. Called in dependency order.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task StartAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the module gracefully. Called in reverse dependency order.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task StopAsync(CancellationToken cancellationToken = default);
}
