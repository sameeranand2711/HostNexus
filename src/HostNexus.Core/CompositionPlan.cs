using HostNexus.Abstractions;

namespace HostNexus.Core;

/// <summary>
/// Immutable composition plan describing module ordering and resolved dependencies.
/// </summary>
public sealed class CompositionPlan
{
    /// <summary>
    /// Gets the modules in dependency-ordered sequence (topologically sorted).
    /// </summary>
    public IReadOnlyList<ModuleIdentity> ExecutionOrder { get; }

    /// <summary>
    /// Gets the descriptors for all modules in the plan.
    /// </summary>
    public IReadOnlyDictionary<ModuleIdentity, ModuleDescriptor> Descriptors { get; }

    /// <summary>
    /// Gets the hosting mode for each module.
    /// </summary>
    public IReadOnlyDictionary<ModuleIdentity, HostingMode> HostingModes { get; }

    /// <summary>
    /// Gets the resolved capability providers for each required capability.
    /// </summary>
    public IReadOnlyDictionary<string, ModuleIdentity> CapabilityProviders { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="CompositionPlan"/> class.
    /// </summary>
    public CompositionPlan(
        IReadOnlyList<ModuleIdentity> executionOrder,
        IReadOnlyDictionary<ModuleIdentity, ModuleDescriptor> descriptors,
        IReadOnlyDictionary<ModuleIdentity, HostingMode> hostingModes,
        IReadOnlyDictionary<string, ModuleIdentity> capabilityProviders)
    {
        ExecutionOrder = executionOrder?.ToList().AsReadOnly() ?? throw new ArgumentNullException(nameof(executionOrder));
        Descriptors = descriptors?.ToDictionary(kvp => kvp.Key, kvp => kvp.Value) ?? throw new ArgumentNullException(nameof(descriptors));
        HostingModes = hostingModes?.ToDictionary(kvp => kvp.Key, kvp => kvp.Value) ?? throw new ArgumentNullException(nameof(hostingModes));
        CapabilityProviders = capabilityProviders?.ToDictionary(kvp => kvp.Key, kvp => kvp.Value) ?? throw new ArgumentNullException(nameof(capabilityProviders));
    }
}
