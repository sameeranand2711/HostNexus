namespace HostNexus.Abstractions;

/// <summary>
/// Lifecycle state of a module.
/// </summary>
public enum ModuleLifecycleState
{
    /// <summary>
    /// Module has been registered but not yet initialized.
    /// </summary>
    Registered,

    /// <summary>
    /// Module is currently initializing.
    /// </summary>
    Initializing,

    /// <summary>
    /// Module has been initialized but not yet started.
    /// </summary>
    Initialized,

    /// <summary>
    /// Module is currently starting.
    /// </summary>
    Starting,

    /// <summary>
    /// Module is running and ready.
    /// </summary>
    Running,

    /// <summary>
    /// Module is currently stopping.
    /// </summary>
    Stopping,

    /// <summary>
    /// Module has stopped.
    /// </summary>
    Stopped,

    /// <summary>
    /// Module encountered a failure during lifecycle transition.
    /// </summary>
    Failed
}
