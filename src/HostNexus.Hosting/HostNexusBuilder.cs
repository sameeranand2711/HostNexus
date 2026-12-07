using System.Linq;
using HostNexus.Abstractions;
using HostNexus.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HostNexus.Hosting;

/// <summary>
/// Builder for configuring and registering modules with HostNexus.
/// </summary>
public sealed class HostNexusBuilder
{
    private readonly IServiceCollection _services;
    private readonly IConfiguration _configuration;
    private readonly List<ModuleRegistration> _registrations = new();
    private readonly Dictionary<ModuleIdentity, IModule> _moduleInstances = new();

    internal HostNexusBuilder(IServiceCollection services, IConfiguration configuration)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    }

    /// <summary>
    /// Adds a module to the composition.
    /// </summary>
    /// <typeparam name="TModule">The module type.</typeparam>
    public HostNexusBuilder AddModule<TModule>() where TModule : IModule, new()
    {
        var module = new TModule();
        var descriptor = module.Descriptor;

        var registration = new ModuleRegistration(
            descriptor,
            (services, config) => module.ConfigureServices(services, config));

        _registrations.Add(registration);
        _moduleInstances[descriptor.Identity] = module;
        return this;
    }

    /// <summary>
    /// Adds a module with a custom factory.
    /// </summary>
    public HostNexusBuilder AddModule(Func<IModule> moduleFactory)
    {
        if (moduleFactory == null)
        {
            throw new ArgumentNullException(nameof(moduleFactory));
        }

        var module = moduleFactory();
        var descriptor = module.Descriptor;

        var registration = new ModuleRegistration(
            descriptor,
            (services, config) => module.ConfigureServices(services, config));

        _registrations.Add(registration);
        _moduleInstances[descriptor.Identity] = module;
        return this;
    }

    internal void Build()
    {
        ApplyConfiguration();
        ValidateUnsupportedSettings();

        var planner = new CompositionPlanner();
        var plan = planner.CreatePlan(_registrations);

        _services.AddSingleton(plan);
        _services.AddSingleton<IModuleRegistry, ModuleRegistry>();

        // Create and register the lifecycle registry
        var lifecycleRegistry = new ModuleLifecycleRegistry();
        foreach (var identity in plan.ExecutionOrder)
        {
            if (_moduleInstances.TryGetValue(identity, out var module))
            {
                var lifecycle = module as IModuleLifecycle;
                lifecycleRegistry.Register(identity, lifecycle);

                // Register module as IEndpointContributor if it implements the interface
                // Use reflection to avoid circular dependency on HostNexus.AspNetCore
                var contributorInterface = module.GetType().GetInterfaces()
                    .FirstOrDefault(i => i.FullName == "HostNexus.AspNetCore.IEndpointContributor");

                if (contributorInterface != null)
                {
                    _services.AddSingleton(contributorInterface, module);
                }
            }
        }
        _services.AddSingleton(lifecycleRegistry);

        _services.AddHostedService<ModuleLifecycleCoordinator>();

        ExecuteModuleRegistrations(plan);
    }

    private void ValidateUnsupportedSettings()
    {
        var options = _configuration.GetSection("HostNexus").Get<HostNexusOptions>() ?? new HostNexusOptions();

        foreach (var registration in _registrations.Where(r => r.Enabled))
        {
            var descriptor = registration.Descriptor;
            var moduleId = descriptor.Identity.Id;

            // Check for unsupported capability filters
            foreach (var requiredCapability in descriptor.RequiredCapabilities)
            {
                if (requiredCapability.Filters.Count > 0)
                {
                    throw new ModuleCompositionException(
                        $"Module '{moduleId}' requires capability '{requiredCapability.CapabilityId}' with filters, " +
                        $"but capability filtering is not supported in v1.0. " +
                        $"Remove the filters or wait for v1.1.0.");
                }
            }

            // Check configuration for this module
            if (options.Modules.TryGetValue(moduleId, out var moduleOptions))
            {
                // Check for unsupported remote availability policies
                if (moduleOptions.AvailabilityPolicy != "RegistrationOnly")
                {
                    // Parse to validate it's a known policy
                    if (!Enum.TryParse<RemoteAvailabilityPolicy>(moduleOptions.AvailabilityPolicy, out var policy))
                    {
                        throw new ModuleCompositionException(
                            $"Module '{moduleId}' specifies unknown availability policy '{moduleOptions.AvailabilityPolicy}'. " +
                            $"Valid values are: RegistrationOnly, RequiredAtStartup, MonitorOnly.");
                    }

                    throw new ModuleCompositionException(
                        $"Module '{moduleId}' specifies availability policy '{moduleOptions.AvailabilityPolicy}', " +
                        $"but remote availability probing is not supported in v1.0. " +
                        $"Use 'RegistrationOnly' or wait for v1.1.0.");
                }

                // Check for explicitly supplied Endpoint (not supported yet)
                var configSection = _configuration.GetSection($"HostNexus:Modules:{moduleId}");
                if (configSection.Exists() && configSection.GetSection("Endpoint").Exists() && !string.IsNullOrWhiteSpace(moduleOptions.Endpoint))
                {
                    throw new ModuleCompositionException(
                        $"Module '{moduleId}' specifies Endpoint '{moduleOptions.Endpoint}', " +
                        $"but remote endpoint configuration is not supported in v1.0. " +
                        $"Remove the Endpoint setting or wait for v1.1.0.");
                }

                // Check for explicitly supplied ProbeTimeoutMs (not supported yet)
                if (configSection.Exists() && configSection.GetSection("ProbeTimeoutMs").Exists())
                {
                    throw new ModuleCompositionException(
                        $"Module '{moduleId}' specifies ProbeTimeoutMs, " +
                        $"but remote availability probing is not supported in v1.0. " +
                        $"Remove the ProbeTimeoutMs setting or wait for v1.1.0.");
                }
            }
        }
    }

    private void ApplyConfiguration()
    {
        var options = _configuration.GetSection("HostNexus").Get<HostNexusOptions>() ?? new HostNexusOptions();

        foreach (var registration in _registrations)
        {
            var moduleId = registration.Descriptor.Identity.Id;
            if (options.Modules.TryGetValue(moduleId, out var moduleOptions))
            {
                registration.Enabled = moduleOptions.Enabled;
                registration.HostingMode = ParseHostingMode(moduleOptions.Mode);
            }
        }
    }

    private HostingMode ParseHostingMode(string mode)
    {
        return mode switch
        {
            "Embedded" => HostingMode.Embedded,
            "StandaloneService" => HostingMode.StandaloneService,
            "Remote" => HostingMode.RemoteConsumer,
            _ => throw new ModuleCompositionException($"Unknown hosting mode: {mode}")
        };
    }

    private void ExecuteModuleRegistrations(CompositionPlan plan)
    {
        var registrationMap = _registrations.ToDictionary(r => r.Descriptor.Identity);

        foreach (var identity in plan.ExecutionOrder)
        {
            if (registrationMap.TryGetValue(identity, out var registration) && registration.Enabled)
            {
                registration.ConfigureServices(_services, _configuration);
            }
        }
    }
}
