using HostNexus.Abstractions;
using HostNexus.Core;
using HostNexus.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NuGet.Versioning;
using Xunit;

namespace HostNexus.Hosting.Tests;

public class UnsupportedSettingsValidationTests
{
    [Fact]
    public void AddHostNexus_WithCapabilityFilters_ThrowsBeforeServiceRegistration()
    {
        // Arrange
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();

        var initialServiceCount = builder.Services.Count;

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new ModuleWithFilters("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("storage", exception.Message);
        Assert.Contains("filters", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("v1.0", exception.Message);

        // Verify services were rolled back
        Assert.Equal(initialServiceCount, builder.Services.Count);
    }

    [Fact]
    public void AddHostNexus_WithRequiredAtStartupPolicy_ThrowsWithUsefulMessage()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "RequiredAtStartup"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("RequiredAtStartup", exception.Message);
        Assert.Contains("RegistrationOnly", exception.Message);
        Assert.Contains("v1.0", exception.Message);
    }

    [Fact]
    public void AddHostNexus_WithMonitorOnlyPolicy_ThrowsWithUsefulMessage()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "MonitorOnly"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("MonitorOnly", exception.Message);
        Assert.Contains("v1.0", exception.Message);
    }

    [Fact]
    public void AddHostNexus_WithUnknownAvailabilityPolicy_ThrowsWithUsefulMessage()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "UnknownPolicy"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("UnknownPolicy", exception.Message);
        Assert.Contains("RegistrationOnly", exception.Message);
        Assert.Contains("RequiredAtStartup", exception.Message);
        Assert.Contains("MonitorOnly", exception.Message);
    }

    [Fact]
    public void AddHostNexus_WithExplicitEndpoint_ThrowsWithUsefulMessage()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:Endpoint"] = "https://example.com/api"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("Endpoint", exception.Message);
        Assert.Contains("https://example.com/api", exception.Message);
        Assert.Contains("v1.0", exception.Message);
    }

    [Fact]
    public void AddHostNexus_WithExplicitProbeTimeout_ThrowsWithUsefulMessage()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:ProbeTimeoutMs"] = "10000"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        // Act & Assert
        var exception = Assert.Throws<ModuleCompositionException>(() =>
        {
            builder.Services.AddHostNexus(builder.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        Assert.Contains("test", exception.Message);
        Assert.Contains("ProbeTimeoutMs", exception.Message);
        Assert.Contains("v1.0", exception.Message);
    }

    [Fact]
    public void AddHostNexus_WithDefaultSupportedConfiguration_Succeeds()
    {
        // Arrange
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:Enabled"] = "true",
                ["HostNexus:Modules:test:Mode"] = "Embedded",
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "RegistrationOnly"
            }!)
            .Build();

        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddConfiguration(config);
        builder.Logging.ClearProviders();

        builder.Services.AddHostNexus(builder.Configuration, nexus =>
        {
            nexus.AddModule(() => new SimpleModule("test"));
        });

        // Act & Assert - should succeed
        using var host = builder.Build();
        Assert.NotNull(host);
    }

    [Fact]
    public void AddHostNexus_AfterFailedValidation_AllowsRetry()
    {
        // Arrange - first attempt with unsupported settings
        var badConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "RequiredAtStartup"
            }!)
            .Build();

        var builder1 = Host.CreateApplicationBuilder();
        builder1.Configuration.AddConfiguration(badConfig);
        builder1.Logging.ClearProviders();

        // First attempt should fail
        Assert.Throws<ModuleCompositionException>(() =>
        {
            builder1.Services.AddHostNexus(builder1.Configuration, nexus =>
            {
                nexus.AddModule(() => new SimpleModule("test"));
            });
        });

        // Arrange - second attempt with corrected settings
        var goodConfig = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HostNexus:Modules:test:AvailabilityPolicy"] = "RegistrationOnly"
            }!)
            .Build();

        var builder2 = Host.CreateApplicationBuilder();
        builder2.Configuration.AddConfiguration(goodConfig);
        builder2.Logging.ClearProviders();

        builder2.Services.AddHostNexus(builder2.Configuration, nexus =>
        {
            nexus.AddModule(() => new SimpleModule("test"));
        });

        // Act & Assert - second attempt should succeed
        using var host = builder2.Build();
        Assert.NotNull(host);
    }

    // Helper modules

    private sealed class ModuleWithFilters : IModule
    {
        public ModuleDescriptor Descriptor { get; }

        public ModuleWithFilters(string id)
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                "Module with filters",
                "Test module",
                new NuGetVersion("1.0.0"),
                requiredCapabilities: new[]
                {
                    new RequiredCapability(
                        "storage",
                        isOptional: false,
                        filters: new Dictionary<string, string> { ["region"] = "us-west" })
                });
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private sealed class SimpleModule : IModule
    {
        public ModuleDescriptor Descriptor { get; }

        public SimpleModule(string id)
        {
            Descriptor = new ModuleDescriptor(
                new ModuleIdentity(id),
                "Simple module",
                "Test module",
                new NuGetVersion("1.0.0"));
        }

        public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
        {
        }
    }
}
