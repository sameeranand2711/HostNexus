using NuGet.Versioning;

namespace HostNexus.Abstractions;

/// <summary>
/// Describes a module dependency with version constraints.
/// </summary>
public sealed class ModuleDependency
{
    /// <summary>
    /// Gets the identity of the required module.
    /// </summary>
    public ModuleIdentity DependsOn { get; }

    /// <summary>
    /// Gets the version range constraint for the dependency.
    /// </summary>
    public VersionRange VersionRange { get; }

    /// <summary>
    /// Gets a value indicating whether this dependency is optional.
    /// </summary>
    public bool IsOptional { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleDependency"/> class.
    /// </summary>
    /// <param name="dependsOn">The required module identity.</param>
    /// <param name="versionRange">The version range constraint.</param>
    /// <param name="isOptional">Whether the dependency is optional.</param>
    public ModuleDependency(ModuleIdentity dependsOn, VersionRange versionRange, bool isOptional = false)
    {
        DependsOn = dependsOn ?? throw new ArgumentNullException(nameof(dependsOn));
        VersionRange = versionRange ?? throw new ArgumentNullException(nameof(versionRange));
        IsOptional = isOptional;
    }
}
