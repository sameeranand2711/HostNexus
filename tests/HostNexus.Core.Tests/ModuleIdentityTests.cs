using HostNexus.Abstractions;
using NuGet.Versioning;

namespace HostNexus.Core.Tests;

public class ModuleIdentityTests
{
    [Fact]
    public void Constructor_WithValidId_SetsProperty()
    {
        var identity = new ModuleIdentity("test-module");
        Assert.Equal("test-module", identity.Id);
    }

    [Fact]
    public void Constructor_WithNullId_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new ModuleIdentity(null!));
    }

    [Fact]
    public void Constructor_WithEmptyId_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new ModuleIdentity(string.Empty));
    }

    [Fact]
    public void Equals_WithSameId_ReturnsTrue()
    {
        var identity1 = new ModuleIdentity("test-module");
        var identity2 = new ModuleIdentity("test-module");
        Assert.True(identity1.Equals(identity2));
    }

    [Fact]
    public void Equals_WithDifferentId_ReturnsFalse()
    {
        var identity1 = new ModuleIdentity("module-1");
        var identity2 = new ModuleIdentity("module-2");
        Assert.False(identity1.Equals(identity2));
    }

    [Fact]
    public void GetHashCode_WithSameId_ReturnsSameHashCode()
    {
        var identity1 = new ModuleIdentity("test-module");
        var identity2 = new ModuleIdentity("test-module");
        Assert.Equal(identity1.GetHashCode(), identity2.GetHashCode());
    }
}
