# HostNexus Known Limitations (v1.0.0-rc.2)

This document lists features that are exposed in the API but not yet fully implemented or have known limitations.

## Module Lifecycle Pattern (Design Limitation)

**Status:** Only module-instance lifecycle is supported

**Supported Pattern:**
```csharp
public class PaymentsModule : IModule, IModuleLifecycle
{
    public ModuleDescriptor Descriptor { get; }
    
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        services.AddScoped<IPaymentService, PaymentService>();
    }
    
    // Lifecycle hooks called on this instance
    public Task InitializeAsync(CancellationToken ct) { /* ... */ }
    public Task StartAsync(CancellationToken ct) { /* ... */ }
    public Task StopAsync(CancellationToken ct) { /* ... */ }
}
```

**Unsupported Pattern:**
```csharp
public class PaymentsModule : IModule
{
    public void ConfigureServices(IServiceCollection services, IConfiguration config)
    {
        // This will be silently ignored - no lifecycle callbacks
        services.AddSingleton<IModuleLifecycle, PaymentsLifecycle>();
    }
}
```

**Current Behavior:**
- Lifecycle discovery only checks if the module instance implements `IModuleLifecycle`
- DI-registered lifecycle handlers are never resolved or invoked
- No error or warning is generated

**Workaround:**
Make your module class implement `IModuleLifecycle` directly.

**Future Consideration:**
- Support keyed service registration for lifecycle handlers
- Support explicit lifecycle association in module descriptor
- Planned for v1.1.0 evaluation

---

## Remote Availability Configuration (Issue #4)

**Status:** Not supported in v1.0 - actively rejected during composition

**What's Exposed:**
- `ModuleOptions.Endpoint` - Remote module endpoint URL
- `ModuleOptions.AvailabilityPolicy` - Availability check policy
- `ModuleOptions.ProbeTimeoutMs` - Probe timeout
- `IRemoteAvailabilityProbe` - Interface for availability checking
- `RemoteAvailabilityPolicy` enum values

**Current Behavior (v1.0):**
- **Validation enforced:** Any availability policy other than `RegistrationOnly` will fail composition with a clear error
- **Validation enforced:** Explicitly configured `Endpoint` values will fail composition
- **Validation enforced:** Explicitly configured `ProbeTimeoutMs` values will fail composition
- Remote modules (HostingMode.RemoteConsumer) skip lifecycle execution
- Only `AvailabilityPolicy = "RegistrationOnly"` is supported

**Error Messages:**
When unsupported remote settings are detected, composition fails before any service registration:
```
Module 'payments' specifies availability policy 'RequiredAtStartup', 
but remote availability probing is not supported in v1.0. 
Use 'RegistrationOnly' or wait for v1.1.0.
```

**Workaround:**
Until v1.1.0, remote module availability must be verified externally before starting the host. Use only `AvailabilityPolicy = "RegistrationOnly"` or omit the setting entirely (defaults to RegistrationOnly).

**Planned Implementation (v1.1.0):**
1. Implement `IRemoteAvailabilityProbe` with HTTP health check
2. Apply availability policies during module initialization:
   - `RegistrationOnly`: No probing (current behavior)
   - `RequiredAtStartup`: Probe during initialization, fail if unavailable
   - `MonitorOnly`: Probe but log warnings instead of failing
3. Add configurable retry policies

---

## Capability Filtering (Issue #5)

**Status:** Not supported in v1.0 - actively rejected during composition

**What's Exposed:**
- `RequiredCapability.Filters` - Dictionary<string, string> for filtering providers
- `ProvidedCapability.Metadata` - Dictionary<string, string> with provider metadata

**Current Behavior (v1.0):**
- **Validation enforced:** Any non-empty `Filters` dictionary will fail composition with a clear error
- Capability resolution only matches by capability ID
- If multiple providers exist for a capability, composition fails with "ambiguous providers"
- No mechanism exists to explicitly select a provider

**Error Messages:**
When capability filters are detected, composition fails before any service registration:
```
Module 'payments' requires capability 'storage' with filters, 
but capability filtering is not supported in v1.0. 
Remove the filters or wait for v1.1.0.
```

**Example of Current Limitation:**
```csharp
// Two modules provide "payment-processing"
moduleA provides: payment-processing { provider: "stripe" }
moduleB provides: payment-processing { provider: "paypal" }

// Consumer wants stripe specifically
moduleC requires: payment-processing { provider: "stripe" }

// v1.0: Fails during composition with clear error about filters
// v1.1.0: Will match only stripe provider
```

**Workaround:**
- Use unique capability IDs per provider: "payment-processing-stripe", "payment-processing-paypal"
- Or register only one provider per capability
- Do not use the `filters` parameter when constructing `RequiredCapability`

**Planned Implementation (v1.1.0):**
1. Apply filters before checking for ambiguity
2. Support wildcards and multiple filters
3. Store per-consumer capability bindings (not global)
4. Provide clear error when filters don't match any provider

---

## StandaloneService Hosting Mode (Issue #4 related)

**Status:** Defined but not differentiated from Embedded

**Current Behavior:**
- `HostingMode.StandaloneService` follows same execution path as `Embedded`
- No independent host is created
- Module runs in the same process

**Planned Implementation:**
Create a separate host process for standalone modules, similar to how ASP.NET Core hosts background services.

---

## Configuration Validation

**Status:** Active validation enforced in v1.0

**Current Behavior:**
- Unknown hosting modes throw with clear message
- Invalid version ranges throw during composition
- Unsupported availability policies throw before service registration
- Explicitly configured remote endpoints throw before service registration
- Explicitly configured probe timeouts throw before service registration
- Capability filters throw before service registration
- Unknown module IDs in configuration are silently ignored (non-breaking)

**Validation Timing:**
All validation occurs during `AddHostNexus()`, before any module `ConfigureServices` callbacks execute. This ensures:
- Failed validation leaves the service collection unchanged
- Developers get immediate, clear feedback
- No partial state is committed

**Future Enhancements (v1.1.0+):**
- Validate endpoint URLs for format correctness when supported
- Warn about configuration for modules that aren't registered

---

## Migration Path

For users who discover these limitations:

1. **If you need remote availability checking:**
   - Implement external health checks before starting the host
   - Use a sidecar or init container pattern
   - Wait for v1.1.0 where this will be implemented

2. **If you need capability filtering:**
   - Use unique capability IDs per variant
   - Example: "storage-s3", "storage-azure" instead of "storage"
   - Wait for v1.1.0 for proper filter support

3. **If you need standalone services:**
   - Run modules in separate processes manually
   - Use HostingMode.RemoteConsumer to consume them
   - Wait for v1.2.0 for automatic standalone hosting

---

## Version Plan

- **v1.0.0**: Core lifecycle, composition, basic capabilities (current)
- **v1.1.0**: Remote availability probing, capability filtering
- **v1.2.0**: Standalone service hosting, advanced remote patterns
