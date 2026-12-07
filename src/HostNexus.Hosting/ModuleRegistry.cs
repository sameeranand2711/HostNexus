using HostNexus.Abstractions;
using HostNexus.Core;
using System.Collections.Concurrent;

namespace HostNexus.Hosting;

/// <summary>
/// Implementation of module registry.
/// </summary>
internal sealed class ModuleRegistry : IModuleRegistry
{
    private readonly CompositionPlan _plan;
    private readonly ConcurrentDictionary<ModuleIdentity, ModuleLifecycleState> _states = new();

    public ModuleRegistry(CompositionPlan plan)
    {
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));

        foreach (var identity in _plan.ExecutionOrder)
        {
            _states[identity] = ModuleLifecycleState.Registered;
        }
    }

    public ModuleLifecycleState GetState(ModuleIdentity identity)
    {
        return _states.TryGetValue(identity, out var state) ? state : ModuleLifecycleState.Registered;
    }

    public IReadOnlyList<ModuleIdentity> GetModules()
    {
        return _plan.ExecutionOrder;
    }

    public ModuleDescriptor? GetDescriptor(ModuleIdentity identity)
    {
        return _plan.Descriptors.TryGetValue(identity, out var descriptor) ? descriptor : null;
    }

    public HostingMode GetHostingMode(ModuleIdentity identity)
    {
        return _plan.HostingModes.TryGetValue(identity, out var mode) ? mode : HostingMode.Embedded;
    }

    internal void SetState(ModuleIdentity identity, ModuleLifecycleState state)
    {
        _states[identity] = state;
    }
}
