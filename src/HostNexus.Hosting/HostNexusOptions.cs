namespace HostNexus.Hosting;

/// <summary>
/// Configuration options for HostNexus.
/// </summary>
public sealed class HostNexusOptions
{
    /// <summary>
    /// Gets or sets the per-module configuration.
    /// </summary>
    public Dictionary<string, ModuleOptions> Modules { get; set; } = new();
}

/// <summary>
/// Configuration options for a specific module.
/// </summary>
public sealed class ModuleOptions
{
    /// <summary>
    /// Gets or sets whether the module is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the hosting mode.
    /// </summary>
    public string Mode { get; set; } = "Embedded";

    /// <summary>
    /// Gets or sets the endpoint for remote consumption.
    /// </summary>
    public string? Endpoint { get; set; }

    /// <summary>
    /// Gets or sets the availability policy for remote modules.
    /// </summary>
    public string AvailabilityPolicy { get; set; } = "RegistrationOnly";

    /// <summary>
    /// Gets or sets the probe timeout in milliseconds.
    /// </summary>
    public int ProbeTimeoutMs { get; set; } = 5000;
}
