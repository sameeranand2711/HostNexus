using HostNexus.Abstractions;

namespace HostNexus.Hosting;

/// <summary>
/// Internal registry that associates module identities with their lifecycle implementations.
/// </summary>
internal sealed class ModuleLifecycleRegistry
{
    private readonly Dictionary<ModuleIdentity, IModuleLifecycle?> _lifecycles = new();

    /// <summary>
    /// Registers a lifecycle implementation for a specific module.
    /// </summary>
    public void Register(ModuleIdentity identity, IModuleLifecycle? lifecycle)
    {
        _lifecycles[identity] = lifecycle;
    }

    /// <summary>
    /// Gets the lifecycle implementation for a specific module.
    /// </summary>
    public IModuleLifecycle? GetLifecycle(ModuleIdentity identity)
    {
        return _lifecycles.TryGetValue(identity, out var lifecycle) ? lifecycle : null;
    }

    /// <summary>
    /// Checks if a module has a lifecycle implementation registered.
    /// </summary>
    public bool HasLifecycle(ModuleIdentity identity)
    {
        return _lifecycles.TryGetValue(identity, out var lifecycle) && lifecycle != null;
    }
}
