using NuGet.Versioning;

namespace HostNexus.Abstractions;

/// <summary>
/// Immutable descriptor defining a module's identity, dependencies, and capabilities.
/// </summary>
public sealed class ModuleDescriptor
{
    /// <summary>
    /// Gets the unique identity of the module.
    /// </summary>
    public ModuleIdentity Identity { get; }

    /// <summary>
    /// Gets the human-readable name of the module.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the description of the module.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the version of the module.
    /// </summary>
    public NuGetVersion Version { get; }

    /// <summary>
    /// Gets the module dependencies.
    /// </summary>
    public IReadOnlyList<ModuleDependency> Dependencies { get; }

    /// <summary>
    /// Gets the capabilities provided by this module.
    /// </summary>
    public IReadOnlyList<ProvidedCapability> ProvidedCapabilities { get; }

    /// <summary>
    /// Gets the capabilities required by this module.
    /// </summary>
    public IReadOnlyList<RequiredCapability> RequiredCapabilities { get; }

    /// <summary>
    /// Gets the supported hosting modes for this module.
    /// </summary>
    public IReadOnlySet<HostingMode> SupportedHostingModes { get; }

    /// <summary>
    /// Gets additional metadata for the module.
    /// </summary>
    public IReadOnlyDictionary<string, string> Metadata { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleDescriptor"/> class.
    /// </summary>
    public ModuleDescriptor(
        ModuleIdentity identity,
        string name,
        string description,
        NuGetVersion version,
        IReadOnlyList<ModuleDependency>? dependencies = null,
        IReadOnlyList<ProvidedCapability>? providedCapabilities = null,
        IReadOnlyList<RequiredCapability>? requiredCapabilities = null,
        IReadOnlySet<HostingMode>? supportedHostingModes = null,
        IReadOnlyDictionary<string, string>? metadata = null)
    {
        Identity = identity ?? throw new ArgumentNullException(nameof(identity));
        Name = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Name cannot be null or whitespace.", nameof(name));
        Description = description ?? string.Empty;
        Version = version ?? throw new ArgumentNullException(nameof(version));
        Dependencies = dependencies ?? Array.Empty<ModuleDependency>();
        ProvidedCapabilities = providedCapabilities ?? Array.Empty<ProvidedCapability>();
        RequiredCapabilities = requiredCapabilities ?? Array.Empty<RequiredCapability>();
        SupportedHostingModes = supportedHostingModes ?? new HashSet<HostingMode> { HostingMode.Embedded };
        Metadata = metadata ?? new Dictionary<string, string>();
    }
}
