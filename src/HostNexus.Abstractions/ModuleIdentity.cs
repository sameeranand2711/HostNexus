namespace HostNexus.Abstractions;

/// <summary>
/// Immutable unique identifier for a module.
/// </summary>
public sealed class ModuleIdentity : IEquatable<ModuleIdentity>
{
    /// <summary>
    /// Gets the unique identifier of the module.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ModuleIdentity"/> class.
    /// </summary>
    /// <param name="id">The unique identifier.</param>
    /// <exception cref="ArgumentException">Thrown when the id is null or whitespace.</exception>
    public ModuleIdentity(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("Module identity cannot be null or whitespace.", nameof(id));
        }

        Id = id;
    }

    /// <inheritdoc/>
    public bool Equals(ModuleIdentity? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return string.Equals(Id, other.Id, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is ModuleIdentity other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Id.GetHashCode(StringComparison.Ordinal);

    /// <inheritdoc/>
    public override string ToString() => Id;

    public static bool operator ==(ModuleIdentity? left, ModuleIdentity? right) =>
        left?.Equals(right) ?? right is null;

    public static bool operator !=(ModuleIdentity? left, ModuleIdentity? right) =>
        !(left == right);
}
