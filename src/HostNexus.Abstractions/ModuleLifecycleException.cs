namespace HostNexus.Abstractions;

/// <summary>
/// Exception thrown when a module lifecycle operation fails.
/// </summary>
public class ModuleLifecycleException : Exception
{
    /// <summary>
    /// Gets the identity of the module that failed.
    /// </summary>
    public ModuleIdentity ModuleIdentity { get; }

    /// <summary>
    /// Gets the lifecycle phase during which the failure occurred.
    /// </summary>
    public string Phase { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleLifecycleException"/> class.
    /// </summary>
    public ModuleLifecycleException(ModuleIdentity moduleIdentity, string phase, string message) : base(message)
    {
        ModuleIdentity = moduleIdentity ?? throw new ArgumentNullException(nameof(moduleIdentity));
        Phase = phase ?? throw new ArgumentNullException(nameof(phase));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleLifecycleException"/> class.
    /// </summary>
    public ModuleLifecycleException(ModuleIdentity moduleIdentity, string phase, string message, Exception innerException)
        : base(message, innerException)
    {
        ModuleIdentity = moduleIdentity ?? throw new ArgumentNullException(nameof(moduleIdentity));
        Phase = phase ?? throw new ArgumentNullException(nameof(phase));
    }
}
