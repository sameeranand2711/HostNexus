using System.Collections.Frozen;

namespace HostNexus.Abstractions;

/// <summary>
/// Describes a capability required by a module.
/// </summary>
public sealed class RequiredCapability
{
    /// <summary>
    /// Gets the unique identifier of the required capability.
    /// </summary>
    public string CapabilityId { get; }

    /// <summary>
    /// Gets a value indicating whether this capability is optional.
    /// </summary>
    public bool IsOptional { get; }

    /// <summary>
    /// Gets filtering criteria for selecting a provider.
    /// </summary>
    public FrozenDictionary<string, string> Filters { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="RequiredCapability"/> class.
    /// </summary>
    /// <param name="capabilityId">The capability identifier.</param>
    /// <param name="isOptional">Whether the capability is optional.</param>
    /// <param name="filters">Provider selection filters.</param>
    public RequiredCapability(string capabilityId, bool isOptional = false, IReadOnlyDictionary<string, string>? filters = null)
    {
        if (string.IsNullOrWhiteSpace(capabilityId))
        {
            throw new ArgumentException("Capability ID cannot be null or whitespace.", nameof(capabilityId));
        }

        CapabilityId = capabilityId;
        IsOptional = isOptional;
        Filters = filters?.ToFrozenDictionary() ?? FrozenDictionary<string, string>.Empty;
    }
}
