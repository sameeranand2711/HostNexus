using HostNexus.Abstractions;

namespace HostNexus.Core;

/// <summary>
/// Represents a module registration with its descriptor and configuration action.
/// </summary>
public sealed class ModuleRegistration
{
    public ModuleDescriptor Descriptor { get; }
    public Action<Microsoft.Extensions.DependencyInjection.IServiceCollection, Microsoft.Extensions.Configuration.IConfiguration> ConfigureServices { get; }
    public HostingMode HostingMode { get; set; }
    public bool Enabled { get; set; }

    public ModuleRegistration(
        ModuleDescriptor descriptor,
        Action<Microsoft.Extensions.DependencyInjection.IServiceCollection, Microsoft.Extensions.Configuration.IConfiguration> configureServices,
        HostingMode hostingMode = HostingMode.Embedded,
        bool enabled = true)
    {
        Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
        ConfigureServices = configureServices ?? throw new ArgumentNullException(nameof(configureServices));
        HostingMode = hostingMode;
        Enabled = enabled;
    }
}
