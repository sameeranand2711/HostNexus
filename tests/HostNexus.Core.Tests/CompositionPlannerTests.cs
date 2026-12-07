using HostNexus.Abstractions;
using HostNexus.Core;
using NuGet.Versioning;

namespace HostNexus.Core.Tests;

public class CompositionPlannerTests
{
    [Fact]
    public void CreatePlan_WithNoRegistrations_ReturnsEmptyPlan()
    {
        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(Array.Empty<ModuleRegistration>());

        Assert.Empty(plan.ExecutionOrder);
        Assert.Empty(plan.Descriptors);
        Assert.Empty(plan.HostingModes);
        Assert.Empty(plan.CapabilityProviders);
    }

    [Fact]
    public void CreatePlan_WithSingleModule_ReturnsPlanWithOneModule()
    {
        var identity = new ModuleIdentity("test-module");
        var descriptor = new ModuleDescriptor(
            identity,
            "Test Module",
            "A test module",
            new NuGetVersion("1.0.0"));

        var registration = new ModuleRegistration(
            descriptor,
            (services, config) => { });

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { registration });

        Assert.Single(plan.ExecutionOrder);
        Assert.Equal(identity, plan.ExecutionOrder[0]);
        Assert.Contains(identity, plan.Descriptors.Keys);
        Assert.Equal(HostingMode.Embedded, plan.HostingModes[identity]);
    }

    [Fact]
    public void CreatePlan_WithDuplicateIdentities_ThrowsModuleCompositionException()
    {
        var identity = new ModuleIdentity("duplicate-module");
        var descriptor1 = new ModuleDescriptor(identity, "Module 1", "First", new NuGetVersion("1.0.0"));
        var descriptor2 = new ModuleDescriptor(identity, "Module 2", "Second", new NuGetVersion("1.0.0"));

        var registrations = new[]
        {
            new ModuleRegistration(descriptor1, (s, c) => { }),
            new ModuleRegistration(descriptor2, (s, c) => { })
        };

        var planner = new CompositionPlanner();
        Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
    }

    [Fact]
    public void CreatePlan_WithDependencies_ReturnsCorrectOrder()
    {
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(moduleA, "Module A", "A", new NuGetVersion("1.0.0"));
        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            dependencies: new[]
            {
                new ModuleDependency(moduleA, VersionRange.Parse("[1.0.0,)"))
            });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorB, (s, c) => { }),
            new ModuleRegistration(descriptorA, (s, c) => { })
        };

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(registrations);

        Assert.Equal(2, plan.ExecutionOrder.Count);
        Assert.Equal(moduleA, plan.ExecutionOrder[0]);
        Assert.Equal(moduleB, plan.ExecutionOrder[1]);
    }

    [Fact]
    public void CreatePlan_WithMissingRequiredDependency_ThrowsModuleCompositionException()
    {
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[]
            {
                new ModuleDependency(moduleB, VersionRange.Parse("[1.0.0,)"), isOptional: false)
            });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { })
        };

        var planner = new CompositionPlanner();
        Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
    }

    [Fact]
    public void CreatePlan_WithOptionalMissingDependency_Succeeds()
    {
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[]
            {
                new ModuleDependency(moduleB, VersionRange.Parse("[1.0.0,)"), isOptional: true)
            });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { })
        };

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(registrations);

        Assert.Single(plan.ExecutionOrder);
        Assert.Equal(moduleA, plan.ExecutionOrder[0]);
    }

    // Composition Regression Tests

    [Fact]
    public void CreatePlan_ImmutableDescriptors_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var identity = new ModuleIdentity("test");
        var mutableMetadata = new Dictionary<string, string> { ["key"] = "original" };
        var descriptor = new ModuleDescriptor(
            identity,
            "Test",
            "Test module",
            new NuGetVersion("1.0.0"),
            metadata: mutableMetadata);

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { new ModuleRegistration(descriptor, (s, c) => { }) });

        // Act - mutate original metadata
        mutableMetadata["key"] = "modified";
        mutableMetadata["newkey"] = "added";

        // Assert - plan metadata unchanged
        var storedDescriptor = plan.Descriptors[identity];
        Assert.Equal("original", storedDescriptor.Metadata["key"]);
        Assert.False(storedDescriptor.Metadata.ContainsKey("newkey"));
    }

    [Fact]
    public void CreatePlan_ImmutableCapabilityMetadata_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var identity = new ModuleIdentity("test");
        var mutableCapabilityMetadata = new Dictionary<string, string> { ["provider"] = "original" };
        var capability = new ProvidedCapability("database", mutableCapabilityMetadata);
        var descriptor = new ModuleDescriptor(
            identity,
            "Test",
            "Test module",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { capability });

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { new ModuleRegistration(descriptor, (s, c) => { }) });

        // Act - mutate original capability metadata
        mutableCapabilityMetadata["provider"] = "modified";

        // Assert - plan capability metadata unchanged
        var storedDescriptor = plan.Descriptors[identity];
        var storedCapability = storedDescriptor.ProvidedCapabilities[0];
        Assert.Equal("original", storedCapability.Metadata["provider"]);
    }

    [Fact]
    public void CreatePlan_VersionConflict_ThrowsWithDetailedMessage()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var moduleC = new ModuleIdentity("module-c");

        // Module B v1.0.0
        var descriptorB = new ModuleDescriptor(moduleB, "Module B", "B", new NuGetVersion("1.0.0"));

        // Module A requires B [1.0.0, 2.0.0)
        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.Parse("[1.0.0, 2.0.0)")) });

        // Module C requires B [2.0.0, 3.0.0) - conflicts with A's requirement
        var descriptorC = new ModuleDescriptor(
            moduleC,
            "Module C",
            "C",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.Parse("[2.0.0, 3.0.0)")) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { }),
            new ModuleRegistration(descriptorC, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("module-b", exception.Message);
        Assert.Contains("1.0.0", exception.Message);
    }

    [Fact]
    public void CreatePlan_BoundaryVersion_SatisfiesRange()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        // Module B v2.0.0 (exact boundary)
        var descriptorB = new ModuleDescriptor(moduleB, "Module B", "B", new NuGetVersion("2.0.0"));

        // Module A requires B [2.0.0, 3.0.0) - 2.0.0 is included
        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.Parse("[2.0.0, 3.0.0)")) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act
        var plan = planner.CreatePlan(registrations);

        // Assert - should succeed with B before A
        Assert.Equal(2, plan.ExecutionOrder.Count);
        Assert.Equal(moduleB, plan.ExecutionOrder[0]);
        Assert.Equal(moduleA, plan.ExecutionOrder[1]);
    }

    [Fact]
    public void CreatePlan_DirectCycle_ThrowsWithCycleDetails()
    {
        // Arrange - A depends on B, B depends on A
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.All) });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleA, VersionRange.All) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("cycle", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("module-a", exception.Message);
    }

    [Fact]
    public void CreatePlan_IndirectCycle_ThrowsWithCycleDetails()
    {
        // Arrange - A → B → C → A
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var moduleC = new ModuleIdentity("module-c");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.All) });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleC, VersionRange.All) });

        var descriptorC = new ModuleDescriptor(
            moduleC,
            "Module C",
            "C",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleA, VersionRange.All) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { }),
            new ModuleRegistration(descriptorC, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("cycle", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreatePlan_MissingCapabilityProvider_ThrowsWithCapabilityName()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] { new RequiredCapability("missing-capability") });

        var registrations = new[] { new ModuleRegistration(descriptorA, (s, c) => { }) };
        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("missing-capability", exception.Message);
    }

    [Fact]
    public void CreatePlan_AmbiguousCapabilityProvider_ThrowsWithProviderNames()
    {
        // Arrange - two modules provide same capability
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var moduleC = new ModuleIdentity("module-c");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("database") });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("database") });

        var descriptorC = new ModuleDescriptor(
            moduleC,
            "Module C",
            "C",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] { new RequiredCapability("database") });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { }),
            new ModuleRegistration(descriptorC, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("database", exception.Message);
        Assert.Contains("module-a", exception.Message);
        Assert.Contains("module-b", exception.Message);
    }

    [Fact]
    public void CreatePlan_OptionalCapabilityPresent_CreatesCorrectDependency()
    {
        // Arrange - register consumer FIRST to verify provider-first ordering
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("cache") });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] { new RequiredCapability("cache", isOptional: true) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorB, (s, c) => { }), // Consumer registered first
            new ModuleRegistration(descriptorA, (s, c) => { })  // Provider registered second
        };

        var planner = new CompositionPlanner();

        // Act
        var plan = planner.CreatePlan(registrations);

        // Assert - A should be before B (capability provider before consumer)
        Assert.Equal(2, plan.ExecutionOrder.Count);
        Assert.Equal(moduleA, plan.ExecutionOrder[0]);
        Assert.Equal(moduleB, plan.ExecutionOrder[1]);

        // Assert - CapabilityProviders binding is correct
        Assert.Contains("cache", plan.CapabilityProviders.Keys);
        Assert.Equal(moduleA, plan.CapabilityProviders["cache"]);
    }

    [Fact]
    public void CreatePlan_OptionalCapabilityAbsent_Succeeds()
    {
        // Arrange
        var moduleB = new ModuleIdentity("module-b");

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] { new RequiredCapability("cache", isOptional: true) });

        var registrations = new[] { new ModuleRegistration(descriptorB, (s, c) => { }) };
        var planner = new CompositionPlanner();

        // Act
        var plan = planner.CreatePlan(registrations);

        // Assert - should succeed with just B
        Assert.Single(plan.ExecutionOrder);
        Assert.Equal(moduleB, plan.ExecutionOrder[0]);
    }

    [Fact]
    public void CreatePlan_DisabledModuleRequiredByEnabled_ThrowsWithModuleName()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.All) });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"));

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }, enabled: true),
            new ModuleRegistration(descriptorB, (s, c) => { }, enabled: false) // B is disabled
        };

        var planner = new CompositionPlanner();

        // Act & Assert - should fail because B is required but disabled
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("module-b", exception.Message);
    }

    [Fact]
    public void CreatePlan_UnsupportedHostingMode_ThrowsWithModuleAndMode()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            supportedHostingModes: new HashSet<HostingMode> { HostingMode.StandaloneService }); // Only supports StandaloneService

        var registrations = new[]
        {
            new ModuleRegistration(
                descriptorA,
                (s, c) => { },
                hostingMode: HostingMode.RemoteConsumer) // But trying to use RemoteConsumer
        };

        var planner = new CompositionPlanner();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("module-a", exception.Message);
        Assert.Contains("RemoteConsumer", exception.Message);
    }

    // Additional Immutability Tests

    [Fact]
    public void CreatePlan_ImmutableDependencies_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var mutableDependencies = new List<ModuleDependency>
        {
            new ModuleDependency(moduleB, VersionRange.All)
        };

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: mutableDependencies);

        var descriptorB = new ModuleDescriptor(moduleB, "Module B", "B", new NuGetVersion("1.0.0"));

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { })
        });

        // Act - mutate original dependencies list
        mutableDependencies.Clear();

        // Assert - plan dependencies unchanged
        var storedDescriptor = plan.Descriptors[moduleA];
        Assert.Single(storedDescriptor.Dependencies);
        Assert.Equal(moduleB, storedDescriptor.Dependencies[0].DependsOn);
    }

    [Fact]
    public void CreatePlan_ImmutableProvidedCapabilities_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var identity = new ModuleIdentity("test");
        var mutableCapabilities = new List<ProvidedCapability>
        {
            new ProvidedCapability("database")
        };

        var descriptor = new ModuleDescriptor(
            identity,
            "Test",
            "Test module",
            new NuGetVersion("1.0.0"),
            providedCapabilities: mutableCapabilities);

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { new ModuleRegistration(descriptor, (s, c) => { }) });

        // Act - mutate original capabilities list
        mutableCapabilities.Clear();

        // Assert - plan capabilities unchanged
        var storedDescriptor = plan.Descriptors[identity];
        Assert.Single(storedDescriptor.ProvidedCapabilities);
        Assert.Equal("database", storedDescriptor.ProvidedCapabilities[0].CapabilityId);
    }

    [Fact]
    public void CreatePlan_ImmutableRequiredCapabilities_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var identity = new ModuleIdentity("test");
        var mutableCapabilities = new List<RequiredCapability>
        {
            new RequiredCapability("cache", isOptional: true)
        };

        var descriptor = new ModuleDescriptor(
            identity,
            "Test",
            "Test module",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: mutableCapabilities);

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { new ModuleRegistration(descriptor, (s, c) => { }) });

        // Act - mutate original capabilities list
        mutableCapabilities.Clear();

        // Assert - plan capabilities unchanged
        var storedDescriptor = plan.Descriptors[identity];
        Assert.Single(storedDescriptor.RequiredCapabilities);
        Assert.Equal("cache", storedDescriptor.RequiredCapabilities[0].CapabilityId);
    }

    [Fact]
    public void CreatePlan_ImmutableSupportedHostingModes_MutatingInputDoesNotAffectPlan()
    {
        // Arrange
        var identity = new ModuleIdentity("test");
        var mutableModes = new HashSet<HostingMode> { HostingMode.Embedded };

        var descriptor = new ModuleDescriptor(
            identity,
            "Test",
            "Test module",
            new NuGetVersion("1.0.0"),
            supportedHostingModes: mutableModes);

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(new[] { new ModuleRegistration(descriptor, (s, c) => { }) });

        // Act - mutate original modes set
        mutableModes.Add(HostingMode.StandaloneService);

        // Assert - plan modes unchanged
        var storedDescriptor = plan.Descriptors[identity];
        Assert.Single(storedDescriptor.SupportedHostingModes);
        Assert.Equal(HostingMode.Embedded, storedDescriptor.SupportedHostingModes.Single());
    }

    // Capability-Induced Cycle Test

    [Fact]
    public void CreatePlan_CapabilityInducedCycle_ThrowsWithCycleDetails()
    {
        // Arrange - A depends on B explicitly, B requires capability from C, C requires capability from A
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var moduleC = new ModuleIdentity("module-c");

        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.All) },
            providedCapabilities: new[] { new ProvidedCapability("auth") });

        var descriptorB = new ModuleDescriptor(
            moduleB,
            "Module B",
            "B",
            new NuGetVersion("1.0.0"),
            requiredCapabilities: new[] { new RequiredCapability("storage") });

        var descriptorC = new ModuleDescriptor(
            moduleC,
            "Module C",
            "C",
            new NuGetVersion("1.0.0"),
            providedCapabilities: new[] { new ProvidedCapability("storage") },
            requiredCapabilities: new[] { new RequiredCapability("auth") });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { }),
            new ModuleRegistration(descriptorC, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert - cycle: A → B (explicit) → C (via storage) → A (via auth)
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("cycle", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    // Version Boundary Tests

    [Fact]
    public void CreatePlan_ExcludedUpperBoundary_RejectsVersion()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        // Module B v3.0.0 (excluded upper boundary)
        var descriptorB = new ModuleDescriptor(moduleB, "Module B", "B", new NuGetVersion("3.0.0"));

        // Module A requires B [2.0.0, 3.0.0) - 3.0.0 is excluded
        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.Parse("[2.0.0, 3.0.0)")) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act & Assert - should fail because 3.0.0 is not in [2.0.0, 3.0.0)
        var exception = Assert.Throws<ModuleCompositionException>(() => planner.CreatePlan(registrations));
        Assert.Contains("module-b", exception.Message);
        Assert.Contains("3.0.0", exception.Message);
    }

    [Fact]
    public void CreatePlan_JustBelowExcludedUpperBoundary_Succeeds()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");

        // Module B v2.9.9 (just below excluded 3.0.0)
        var descriptorB = new ModuleDescriptor(moduleB, "Module B", "B", new NuGetVersion("2.9.9"));

        // Module A requires B [2.0.0, 3.0.0) - 2.9.9 is included
        var descriptorA = new ModuleDescriptor(
            moduleA,
            "Module A",
            "A",
            new NuGetVersion("1.0.0"),
            dependencies: new[] { new ModuleDependency(moduleB, VersionRange.Parse("[2.0.0, 3.0.0)")) });

        var registrations = new[]
        {
            new ModuleRegistration(descriptorA, (s, c) => { }),
            new ModuleRegistration(descriptorB, (s, c) => { })
        };

        var planner = new CompositionPlanner();

        // Act
        var plan = planner.CreatePlan(registrations);

        // Assert - should succeed with B before A
        Assert.Equal(2, plan.ExecutionOrder.Count);
        Assert.Equal(moduleB, plan.ExecutionOrder[0]);
        Assert.Equal(moduleA, plan.ExecutionOrder[1]);
    }

    // CompositionPlan Direct Construction Immutability Tests

    [Fact]
    public void CompositionPlan_DirectConstruction_MutatingInputsDoesNotAffectPlan()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var moduleB = new ModuleIdentity("module-b");
        var descriptorA = new ModuleDescriptor(moduleA, "A", "Module A", new NuGetVersion("1.0.0"));
        var descriptorB = new ModuleDescriptor(moduleB, "B", "Module B", new NuGetVersion("1.0.0"));

        var mutableOrder = new List<ModuleIdentity> { moduleA, moduleB };
        var mutableDescriptors = new Dictionary<ModuleIdentity, ModuleDescriptor>
        {
            { moduleA, descriptorA },
            { moduleB, descriptorB }
        };
        var mutableModes = new Dictionary<ModuleIdentity, HostingMode>
        {
            { moduleA, HostingMode.Embedded },
            { moduleB, HostingMode.Embedded }
        };
        var mutableProviders = new Dictionary<string, ModuleIdentity>
        {
            { "cache", moduleA }
        };

        // Act - construct plan from mutable collections
        var plan = new CompositionPlan(mutableOrder, mutableDescriptors, mutableModes, mutableProviders);

        // Mutate all original collections
        mutableOrder.Clear();
        mutableOrder.Add(moduleB);
        mutableDescriptors.Remove(moduleA);
        mutableModes[moduleA] = HostingMode.StandaloneService;
        mutableProviders["cache"] = moduleB;
        mutableProviders["database"] = moduleA;

        // Assert - plan retains original values
        Assert.Equal(2, plan.ExecutionOrder.Count);
        Assert.Equal(moduleA, plan.ExecutionOrder[0]);
        Assert.Equal(moduleB, plan.ExecutionOrder[1]);

        Assert.Equal(2, plan.Descriptors.Count);
        Assert.True(plan.Descriptors.ContainsKey(moduleA));
        Assert.True(plan.Descriptors.ContainsKey(moduleB));

        Assert.Equal(HostingMode.Embedded, plan.HostingModes[moduleA]);
        Assert.Equal(HostingMode.Embedded, plan.HostingModes[moduleB]);

        Assert.Single(plan.CapabilityProviders);
        Assert.Equal(moduleA, plan.CapabilityProviders["cache"]);
        Assert.False(plan.CapabilityProviders.ContainsKey("database"));
    }

    [Fact]
    public void RequiredCapability_FiltersImmutability_MutatingInputDoesNotAffectStored()
    {
        // Arrange
        var mutableFilters = new Dictionary<string, string>
        {
            { "region", "us-west" },
            { "tier", "premium" }
        };

        var capability = new RequiredCapability("storage", isOptional: false, filters: mutableFilters);

        // Act - mutate original filters
        mutableFilters["region"] = "eu-central";
        mutableFilters["tier"] = "basic";
        mutableFilters.Clear();

        // Assert - stored filters unchanged
        Assert.Equal(2, capability.Filters.Count);
        Assert.Equal("us-west", capability.Filters["region"]);
        Assert.Equal("premium", capability.Filters["tier"]);
    }

    [Fact]
    public void CompositionPlan_ExposedCollections_RejectMutationThroughInterfaces()
    {
        // Arrange
        var moduleA = new ModuleIdentity("module-a");
        var descriptorA = new ModuleDescriptor(moduleA, "A", "Module A", new NuGetVersion("1.0.0"));

        var plan = new CompositionPlan(
            new[] { moduleA },
            new Dictionary<ModuleIdentity, ModuleDescriptor> { { moduleA, descriptorA } },
            new Dictionary<ModuleIdentity, HostingMode> { { moduleA, HostingMode.Embedded } },
            new Dictionary<string, ModuleIdentity> { { "cache", moduleA } });

        // Act & Assert - ExecutionOrder: cannot cast to mutable list
        if (plan.ExecutionOrder is IList<ModuleIdentity> mutableList)
        {
            Assert.True(mutableList.IsReadOnly, "ExecutionOrder should be read-only");
            Assert.Throws<NotSupportedException>(() => mutableList.Add(new ModuleIdentity("intruder")));
            Assert.Single(plan.ExecutionOrder); // Unchanged
        }

        // Act & Assert - Descriptors: FrozenDictionary rejects mutations
        Assert.Throws<NotSupportedException>(() =>
        {
            if (plan.Descriptors is IDictionary<ModuleIdentity, ModuleDescriptor> dict)
            {
                dict[new ModuleIdentity("intruder")] = descriptorA;
            }
        });

        // Act & Assert - HostingModes: FrozenDictionary rejects mutations
        Assert.Throws<NotSupportedException>(() =>
        {
            if (plan.HostingModes is IDictionary<ModuleIdentity, HostingMode> dict)
            {
                dict[moduleA] = HostingMode.StandaloneService;
            }
        });

        // Act & Assert - CapabilityProviders: FrozenDictionary rejects mutations
        Assert.Throws<NotSupportedException>(() =>
        {
            if (plan.CapabilityProviders is IDictionary<string, ModuleIdentity> dict)
            {
                dict["database"] = moduleA;
            }
        });

        // Final verification - all collections unchanged
        Assert.Single(plan.ExecutionOrder);
        Assert.Single(plan.Descriptors);
        Assert.Single(plan.HostingModes);
        Assert.Single(plan.CapabilityProviders);
    }
}
