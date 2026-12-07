namespace HostNexus.Abstractions;

/// <summary>
/// Specifies how a module is hosted within the application.
/// </summary>
public enum HostingMode
{
    /// <summary>
    /// Module implementation is registered directly within the application process.
    /// </summary>
    Embedded,

    /// <summary>
    /// Module implementation is hosted within an independent application host.
    /// </summary>
    StandaloneService,

    /// <summary>
    /// Consumer-provided implementation registered for a remotely hosted module.
    /// </summary>
    RemoteConsumer
}
