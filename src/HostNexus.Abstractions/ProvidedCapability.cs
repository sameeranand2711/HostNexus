using System.Collections.Frozen;

namespace HostNexus.Abstractions;

/// <summary>
/// Describes a capability provided by a module.
/// </summary>
public sealed class ProvidedCapability
{
    /// <summary>
    /// Gets the unique identifier of the capability.
    /// </summary>
    public string CapabilityId { get; }

    /// <summary>
    /// Gets additional metadata about the capability.
    /// </summary>
    public FrozenDictionary<string, string> Metadata { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ProvidedCapability"/> class.
    /// </summary>
    /// <param name="capabilityId">The capability identifier.</param>
    /// <param name="metadata">Additional metadata.</param>
    public ProvidedCapability(string capabilityId, IReadOnlyDictionary<string, string>? metadata = null)
    {
        if (string.IsNullOrWhiteSpace(capabilityId))
        {
            throw new ArgumentException("Capability ID cannot be null or whitespace.", nameof(capabilityId));
        }

        CapabilityId = capabilityId;
        Metadata = metadata?.ToFrozenDictionary() ?? FrozenDictionary<string, string>.Empty;
    }
}
