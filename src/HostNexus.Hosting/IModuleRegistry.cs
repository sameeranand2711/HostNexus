using HostNexus.Abstractions;

namespace HostNexus.Hosting;

/// <summary>
/// Registry providing access to module runtime information.
/// </summary>
public interface IModuleRegistry
{
    /// <summary>
    /// Gets the current lifecycle state of a module.
    /// </summary>
    ModuleLifecycleState GetState(ModuleIdentity identity);

    /// <summary>
    /// Gets all registered module identities.
    /// </summary>
    IReadOnlyList<ModuleIdentity> GetModules();

    /// <summary>
    /// Gets the descriptor for a module.
    /// </summary>
    ModuleDescriptor? GetDescriptor(ModuleIdentity identity);

    /// <summary>
    /// Gets the hosting mode for a module.
    /// </summary>
    HostingMode GetHostingMode(ModuleIdentity identity);
}
