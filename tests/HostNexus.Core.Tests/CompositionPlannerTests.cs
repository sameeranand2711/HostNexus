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
}
