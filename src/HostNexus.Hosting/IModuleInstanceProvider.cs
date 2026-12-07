using HostNexus.Abstractions;

namespace HostNexus.Hosting;

/// <summary>
/// Provides access to module instances.
/// </summary>
public interface IModuleInstanceProvider
{
    /// <summary>
    /// Gets the module instance for the specified identity, or null if not found.
    /// </summary>
    IModule? GetInstance(ModuleIdentity identity);

    /// <summary>
    /// Gets all module instances.
    /// </summary>
    IEnumerable<IModule> GetAllInstances();
}

internal sealed class ModuleInstanceProvider : IModuleInstanceProvider
{
    private readonly IReadOnlyDictionary<ModuleIdentity, IModule> _instances;

    public ModuleInstanceProvider(IReadOnlyDictionary<ModuleIdentity, IModule> instances)
    {
        _instances = instances;
    }

    public IModule? GetInstance(ModuleIdentity identity)
    {
        return _instances.TryGetValue(identity, out var module) ? module : null;
    }

    public IEnumerable<IModule> GetAllInstances()
    {
        return _instances.Values;
    }
}
