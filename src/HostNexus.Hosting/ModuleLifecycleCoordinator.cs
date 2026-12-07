using HostNexus.Abstractions;
using HostNexus.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace HostNexus.Hosting;

/// <summary>
/// Coordinates module lifecycle execution in dependency order.
/// </summary>
internal sealed class ModuleLifecycleCoordinator : IHostedLifecycleService
{
    private readonly CompositionPlan _plan;
    private readonly IServiceProvider _serviceProvider;
    private readonly ModuleRegistry _registry;
    private readonly ModuleLifecycleRegistry _lifecycleRegistry;
    private readonly ILogger<ModuleLifecycleCoordinator> _logger;
    private readonly List<ModuleIdentity> _initializedModules = new();
    private readonly List<ModuleIdentity> _startedModules = new();
    private bool _startupFailed;

    public ModuleLifecycleCoordinator(
        CompositionPlan plan,
        IServiceProvider serviceProvider,
        IModuleRegistry registry,
        ModuleLifecycleRegistry lifecycleRegistry,
        ILogger<ModuleLifecycleCoordinator> logger)
    {
        _plan = plan ?? throw new ArgumentNullException(nameof(plan));
        _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        _registry = (ModuleRegistry)(registry ?? throw new ArgumentNullException(nameof(registry)));
        _lifecycleRegistry = lifecycleRegistry ?? throw new ArgumentNullException(nameof(lifecycleRegistry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task StartingAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HostNexus: Beginning module initialization");

        foreach (var identity in _plan.ExecutionOrder)
        {
            if (_plan.HostingModes[identity] == HostingMode.RemoteConsumer)
            {
                _logger.LogInformation("Module {ModuleId}: Skipping lifecycle (remote consumer)", identity);
                continue;
            }

            await InitializeModuleAsync(identity, cancellationToken);
        }

        _logger.LogInformation("HostNexus: Module initialization complete");
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("HostNexus: Beginning module startup");

        foreach (var identity in _plan.ExecutionOrder)
        {
            if (_plan.HostingModes[identity] == HostingMode.RemoteConsumer)
            {
                continue;
            }

            await StartModuleAsync(identity, cancellationToken);
        }

        _logger.LogInformation("HostNexus: All modules started successfully");
    }

    public Task StartedAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public async Task StoppingAsync(CancellationToken cancellationToken)
    {
        if (_startupFailed)
        {
            _logger.LogInformation("HostNexus: Skipping shutdown coordination (already cleaned up after startup failure)");
            return;
        }

        _logger.LogInformation("HostNexus: Beginning module shutdown");

        // Use the provided cancellation token, don't substitute our own
        for (int i = _startedModules.Count - 1; i >= 0; i--)
        {
            var identity = _startedModules[i];
            await StopModuleAsync(identity, cancellationToken);
        }

        _logger.LogInformation("HostNexus: Module shutdown complete");
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    public Task StoppedAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    private async Task InitializeModuleAsync(ModuleIdentity identity, CancellationToken cancellationToken)
    {
        try
        {
            _registry.SetState(identity, ModuleLifecycleState.Initializing);
            _logger.LogInformation("Module {ModuleId}: Initializing", identity);

            var lifecycle = _lifecycleRegistry.GetLifecycle(identity);
            if (lifecycle != null)
            {
                await lifecycle.InitializeAsync(cancellationToken);
            }

            _registry.SetState(identity, ModuleLifecycleState.Initialized);
            _initializedModules.Add(identity);
            _logger.LogInformation("Module {ModuleId}: Initialized", identity);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation requested via supplied token - perform cleanup but preserve cancellation
            _registry.SetState(identity, ModuleLifecycleState.Failed);
            _logger.LogWarning("Module {ModuleId}: Initialization canceled", identity);
            await CleanupAfterFailureAsync(identity);
            throw; // Preserve OperationCanceledException
        }
        catch (Exception ex)
        {
            _registry.SetState(identity, ModuleLifecycleState.Failed);
            _logger.LogError(ex, "Module {ModuleId}: Initialization failed", identity);
            await CleanupAfterFailureAsync(identity);
            throw new ModuleLifecycleException(identity, "Initialization", $"Module '{identity}' failed to initialize.", ex);
        }
    }

    private async Task StartModuleAsync(ModuleIdentity identity, CancellationToken cancellationToken)
    {
        try
        {
            _registry.SetState(identity, ModuleLifecycleState.Starting);
            _logger.LogInformation("Module {ModuleId}: Starting", identity);

            var lifecycle = _lifecycleRegistry.GetLifecycle(identity);
            if (lifecycle != null)
            {
                await lifecycle.StartAsync(cancellationToken);
            }

            _registry.SetState(identity, ModuleLifecycleState.Running);
            _startedModules.Add(identity);
            _logger.LogInformation("Module {ModuleId}: Running", identity);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Cancellation requested via supplied token - perform cleanup but preserve cancellation
            _registry.SetState(identity, ModuleLifecycleState.Failed);
            _logger.LogWarning("Module {ModuleId}: Startup canceled", identity);
            await CleanupAfterFailureAsync(identity);
            throw; // Preserve OperationCanceledException
        }
        catch (Exception ex)
        {
            _registry.SetState(identity, ModuleLifecycleState.Failed);
            _logger.LogError(ex, "Module {ModuleId}: Startup failed", identity);
            await CleanupAfterFailureAsync(identity);
            throw new ModuleLifecycleException(identity, "Startup", $"Module '{identity}' failed to start.", ex);
        }
    }

    private async Task StopModuleAsync(ModuleIdentity identity, CancellationToken cancellationToken)
    {
        try
        {
            _registry.SetState(identity, ModuleLifecycleState.Stopping);
            _logger.LogInformation("Module {ModuleId}: Stopping", identity);

            var lifecycle = _lifecycleRegistry.GetLifecycle(identity);
            if (lifecycle != null)
            {
                await lifecycle.StopAsync(cancellationToken);
            }

            _registry.SetState(identity, ModuleLifecycleState.Stopped);
            _logger.LogInformation("Module {ModuleId}: Stopped", identity);
        }
        catch (Exception ex)
        {
            _registry.SetState(identity, ModuleLifecycleState.Failed);
            _logger.LogError(ex, "Module {ModuleId}: Error during shutdown (continuing)", identity);
        }
    }

    private async Task CleanupAfterFailureAsync(ModuleIdentity failedModule)
    {
        _startupFailed = true;
        _logger.LogWarning("HostNexus: Cleaning up after startup failure in module '{ModuleId}'", failedModule);

        using var cleanupCts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        // Build the complete set of modules needing cleanup in reverse execution order
        // This includes: started modules, initialized modules, and the failed module itself
        var modulesToCleanup = new HashSet<ModuleIdentity>();
        modulesToCleanup.UnionWith(_startedModules);
        modulesToCleanup.UnionWith(_initializedModules);
        modulesToCleanup.Add(failedModule); // Include the module that failed

        // Clean up in reverse dependency order (reverse of execution order)
        for (int i = _plan.ExecutionOrder.Count - 1; i >= 0; i--)
        {
            var identity = _plan.ExecutionOrder[i];

            if (!modulesToCleanup.Contains(identity))
            {
                continue; // Skip modules that were never touched
            }

            try
            {
                var currentState = _registry.GetState(identity);

                // Preserve the failure state if this is the module that failed
                bool isFailedModule = identity.Equals(failedModule);

                _logger.LogInformation("Module {ModuleId}: Cleaning up (was in state: {State})", identity, currentState);

                var lifecycle = _lifecycleRegistry.GetLifecycle(identity);
                if (lifecycle != null)
                {
                    await lifecycle.StopAsync(cleanupCts.Token);
                }

                // Set final state: preserve Failed for the failed module, otherwise Stopped
                if (!isFailedModule || currentState != ModuleLifecycleState.Failed)
                {
                    _registry.SetState(identity, ModuleLifecycleState.Stopped);
                }
                // If it's the failed module already marked Failed, leave it as Failed
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Module {ModuleId}: Error during cleanup", identity);
                _registry.SetState(identity, ModuleLifecycleState.Failed);
            }
        }
    }
}
