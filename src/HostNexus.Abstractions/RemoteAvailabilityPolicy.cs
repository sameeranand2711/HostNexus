namespace HostNexus.Abstractions;

/// <summary>
/// Specifies the availability policy for a remotely consumed module.
/// </summary>
public enum RemoteAvailabilityPolicy
{
    /// <summary>
    /// Validate registration and configuration only; do not check network availability.
    /// </summary>
    RegistrationOnly,

    /// <summary>
    /// Require a successful availability probe before startup completes.
    /// </summary>
    RequiredAtStartup,

    /// <summary>
    /// Allow startup without availability check; monitor availability separately.
    /// </summary>
    MonitorOnly
}
