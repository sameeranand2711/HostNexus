using HostNexus.Abstractions;
using HostNexus.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NuGet.Versioning;
using Xunit;

namespace HostNexus.Hosting.Tests;

public class ModuleInstanceProviderTests
{
    [Fact]
    public void DisabledModules_NotIncludedInProvider()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:enabled:Enabled"] = "true",
                ["HostNexus:Modules:disabled:Enabled"] = "false"
            })
            .Build();

        var services = new ServiceCollection();

        // Act
        services.AddHostNexus(config, nexus =>
        {
            nexus.AddModule(() => new EnabledTestModule());
            nexus.AddModule(() => new DisabledTestModule());
        });

        var provider = services.BuildServiceProvider();
        var instanceProvider = provider.GetRequiredService<IModuleInstanceProvider>();

        // Assert
        var allInstances = instanceProvider.GetAllInstances().ToList();
        Assert.Single(allInstances);
        Assert.Equal("enabled", ((IModule)allInstances[0]).Descriptor.Identity.Id);

        var enabledInstance = instanceProvider.GetInstance(new ModuleIdentity("enabled"));
        Assert.NotNull(enabledInstance);

        var disabledInstance = instanceProvider.GetInstance(new ModuleIdentity("disabled"));
        Assert.Null(disabledInstance);
    }

    private class EnabledTestModule : IModule
    {
        public ModuleDescriptor Descriptor { get; }

        public EnabledTestModule()
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity("enabled"),
                "Enabled Module",
                "Test module that is enabled",
                new NuGetVersion("1.0.0"));
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private class DisabledTestModule : IModule
    {
        public ModuleDescriptor Descriptor { get; }

        public DisabledTestModule()
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity("disabled"),
                "Disabled Module",
                "Test module that is disabled",
                new NuGetVersion("1.0.0"));
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }
}
