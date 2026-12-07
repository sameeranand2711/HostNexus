using HostNexus.Abstractions;

namespace HostNexus.Core;

/// <summary>
/// Creates composition plans from module registrations.
/// </summary>
public sealed class CompositionPlanner
{
    /// <summary>
    /// Creates a composition plan from the provided registrations.
    /// </summary>
    /// <param name="registrations">Module registrations.</param>
    /// <returns>An immutable composition plan.</returns>
    /// <exception cref="ModuleCompositionException">Thrown when composition validation fails.</exception>
    public CompositionPlan CreatePlan(IReadOnlyList<ModuleRegistration> registrations)
    {
        if (registrations == null)
        {
            throw new ArgumentNullException(nameof(registrations));
        }

        var enabledRegistrations = registrations.Where(r => r.Enabled).ToList();

        ValidateDuplicateIdentities(enabledRegistrations);
        ValidateDependencies(enabledRegistrations);
        ValidateHostingModes(enabledRegistrations);

        var capabilityProviders = ResolveCapabilities(enabledRegistrations);
        var executionOrder = TopologicalSort(enabledRegistrations, capabilityProviders);

        var descriptors = enabledRegistrations.ToDictionary(r => r.Descriptor.Identity, r => r.Descriptor);
        var hostingModes = enabledRegistrations.ToDictionary(r => r.Descriptor.Identity, r => r.HostingMode);

        return new CompositionPlan(executionOrder, descriptors, hostingModes, capabilityProviders);
    }

    private void ValidateDuplicateIdentities(List<ModuleRegistration> registrations)
    {
        var duplicates = registrations
            .GroupBy(r => r.Descriptor.Identity)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicates.Any())
        {
            throw new ModuleCompositionException($"Duplicate module identities: {string.Join(", ", duplicates)}");
        }
    }

    private void ValidateDependencies(List<ModuleRegistration> registrations)
    {
        var moduleMap = registrations.ToDictionary(r => r.Descriptor.Identity);

        foreach (var registration in registrations)
        {
            foreach (var dependency in registration.Descriptor.Dependencies)
            {
                if (!moduleMap.TryGetValue(dependency.DependsOn, out var dependencyReg))
                {
                    if (!dependency.IsOptional)
                    {
                        throw new ModuleCompositionException(
                            registration.Descriptor.Identity,
                            $"Required dependency '{dependency.DependsOn}' not found for module '{registration.Descriptor.Identity}'.");
                    }
                    continue;
                }

                var dependencyVersion = dependencyReg.Descriptor.Version;
                if (!dependency.VersionRange.Satisfies(dependencyVersion))
                {
                    throw new ModuleCompositionException(
                        registration.Descriptor.Identity,
                        $"Dependency '{dependency.DependsOn}' version {dependencyVersion} does not satisfy range {dependency.VersionRange} required by '{registration.Descriptor.Identity}'.");
                }
            }
        }
    }

    private void ValidateHostingModes(List<ModuleRegistration> registrations)
    {
        foreach (var registration in registrations)
        {
            if (!registration.Descriptor.SupportedHostingModes.Contains(registration.HostingMode))
            {
                throw new ModuleCompositionException(
                    registration.Descriptor.Identity,
                    $"Module '{registration.Descriptor.Identity}' does not support hosting mode '{registration.HostingMode}'.");
            }
        }
    }

    private Dictionary<string, ModuleIdentity> ResolveCapabilities(List<ModuleRegistration> registrations)
    {
        var providers = new Dictionary<string, List<ModuleIdentity>>();

        foreach (var registration in registrations)
        {
            foreach (var capability in registration.Descriptor.ProvidedCapabilities)
            {
                if (!providers.ContainsKey(capability.CapabilityId))
                {
                    providers[capability.CapabilityId] = new List<ModuleIdentity>();
                }
                providers[capability.CapabilityId].Add(registration.Descriptor.Identity);
            }
        }

        var resolved = new Dictionary<string, ModuleIdentity>();
        var moduleMap = registrations.ToDictionary(r => r.Descriptor.Identity);

        foreach (var registration in registrations)
        {
            foreach (var required in registration.Descriptor.RequiredCapabilities)
            {
                if (!providers.TryGetValue(required.CapabilityId, out var capabilityProviders))
                {
                    if (!required.IsOptional)
                    {
                        throw new ModuleCompositionException(
                            registration.Descriptor.Identity,
                            $"Required capability '{required.CapabilityId}' not provided by any module.");
                    }
                    continue;
                }

                if (capabilityProviders.Count > 1)
                {
                    throw new ModuleCompositionException(
                        registration.Descriptor.Identity,
                        $"Multiple providers for capability '{required.CapabilityId}': {string.Join(", ", capabilityProviders)}. Explicit selection required.");
                }

                resolved[required.CapabilityId] = capabilityProviders[0];
            }
        }

        return resolved;
    }

    private List<ModuleIdentity> TopologicalSort(
        List<ModuleRegistration> registrations,
        Dictionary<string, ModuleIdentity> capabilityProviders)
    {
        var moduleMap = registrations.ToDictionary(r => r.Descriptor.Identity);
        var sorted = new List<ModuleIdentity>();
        var visiting = new HashSet<ModuleIdentity>();
        var visited = new HashSet<ModuleIdentity>();

        foreach (var registration in registrations)
        {
            Visit(registration.Descriptor.Identity, moduleMap, capabilityProviders, visiting, visited, sorted);
        }

        return sorted;
    }

    private void Visit(
        ModuleIdentity identity,
        Dictionary<ModuleIdentity, ModuleRegistration> moduleMap,
        Dictionary<string, ModuleIdentity> capabilityProviders,
        HashSet<ModuleIdentity> visiting,
        HashSet<ModuleIdentity> visited,
        List<ModuleIdentity> sorted)
    {
        if (visited.Contains(identity))
        {
            return;
        }

        if (visiting.Contains(identity))
        {
            throw new ModuleCompositionException(identity, $"Dependency cycle detected involving module '{identity}'.");
        }

        visiting.Add(identity);

        var registration = moduleMap[identity];

        foreach (var dependency in registration.Descriptor.Dependencies)
        {
            if (moduleMap.ContainsKey(dependency.DependsOn))
            {
                Visit(dependency.DependsOn, moduleMap, capabilityProviders, visiting, visited, sorted);
            }
        }

        foreach (var required in registration.Descriptor.RequiredCapabilities)
        {
            if (capabilityProviders.TryGetValue(required.CapabilityId, out var provider))
            {
                Visit(provider, moduleMap, capabilityProviders, visiting, visited, sorted);
            }
        }

        visiting.Remove(identity);
        visited.Add(identity);
        sorted.Add(identity);
    }
}
