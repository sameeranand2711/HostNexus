namespace HostNexus.Abstractions;

/// <summary>
/// Exception thrown when module composition fails.
/// </summary>
public class ModuleCompositionException : Exception
{
    /// <summary>
    /// Gets the identity of the module that caused the failure, if applicable.
    /// </summary>
    public ModuleIdentity? ModuleIdentity { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleCompositionException"/> class.
    /// </summary>
    public ModuleCompositionException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleCompositionException"/> class.
    /// </summary>
    public ModuleCompositionException(string message, Exception innerException) : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleCompositionException"/> class.
    /// </summary>
    public ModuleCompositionException(ModuleIdentity moduleIdentity, string message) : base(message)
    {
        ModuleIdentity = moduleIdentity;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleCompositionException"/> class.
    /// </summary>
    public ModuleCompositionException(ModuleIdentity moduleIdentity, string message, Exception innerException) : base(message, innerException)
    {
        ModuleIdentity = moduleIdentity;
    }
}
