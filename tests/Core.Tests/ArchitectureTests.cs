using Core.Domain;

namespace Core.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void CoreAssembly_DoesNotReference_EntityFrameworkCore()
    {
        var coreAssembly = typeof(Order).Assembly;
        var referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        Assert.DoesNotContain(referencedAssemblies,
            a => a.Name != null && a.Name.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CoreAssembly_DoesNotReference_AspNetCore()
    {
        var coreAssembly = typeof(Order).Assembly;
        var referencedAssemblies = coreAssembly.GetReferencedAssemblies();

        Assert.DoesNotContain(referencedAssemblies,
            a => a.Name != null && a.Name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase));
    }
}
