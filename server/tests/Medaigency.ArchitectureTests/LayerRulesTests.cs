using System.Reflection;
using NetArchTest.Rules;

namespace Medaigency.ArchitectureTests;

/// <summary>Enforces README rules 2 and 3 (no cross-service references, dependencies point inwards) and part of rule 4.</summary>
public sealed class LayerRulesTests
{
    private static readonly string[] Services = ["Organizations", "Identity", "Audit", "SosIntake", "Routing", "Incidents"];
    private static readonly string[] Frameworks = ["Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Grpc"];

    public static TheoryData<string> ServiceNames => new(Services);

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Domain_depends_only_on_the_base_library_and_the_shared_kernel(string service)
    {
        // Compiler-generated helpers (such as <>z__ReadOnlyList for collection expressions) have no namespace; skip them.
        var result = Types.InAssembly(Layer(service, "Domain")).That().DoNotHaveNameStartingWith("<>").Should()
            .OnlyHaveDependenciesOn("System", "Microsoft.CodeAnalysis", "Medaigency.SharedKernel", Of(service, "Domain"))
            .GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Application_depends_on_no_outer_layer_or_framework(string service) =>
        AssertNoDependency(Layer(service, "Application"), [Of(service, "Infrastructure"), Of(service, "Api"), .. Frameworks]);

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Api_never_touches_the_database(string service) =>
        AssertNoDependency(Layer(service, "Api"), ["Microsoft.EntityFrameworkCore", "Npgsql"]);

    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void Services_never_reference_each_other(string service)
    {
        string[] others = [.. Services.Where(s => s != service).Select(s => $"Medaigency.{s}")];
        foreach (var layer in new[] { "Domain", "Application", "Infrastructure", "Api" })
        {
            AssertNoDependency(Layer(service, layer), others);
        }
    }

    [Fact]
    public void Shared_kernel_depends_only_on_the_base_library()
    {
        var result = Types.InAssembly(Assembly.Load("Medaigency.SharedKernel")).Should()
            .OnlyHaveDependenciesOn("System", "Microsoft.CodeAnalysis", "Medaigency.SharedKernel")
            .GetResult();
        Assert.True(result.IsSuccessful, Describe(result));
    }

    /// <summary>Proves the checker sees real dependencies, so the rules above cannot pass without checking anything.</summary>
    [Theory]
    [MemberData(nameof(ServiceNames))]
    public void The_checker_detects_known_dependencies(string service)
    {
        if (service != "Routing")
        {
            // Routing is stateless: no database.
            Assert.False(Types.InAssembly(Layer(service, "Infrastructure")).ShouldNot().HaveDependencyOn("Microsoft.EntityFrameworkCore").GetResult().IsSuccessful);
        }

        Assert.False(Types.InAssembly(Layer(service, "Infrastructure")).ShouldNot().HaveDependencyOn(Of(service, "Domain")).GetResult().IsSuccessful);
    }

    private static string Of(string service, string layer) => $"Medaigency.{service}.{layer}";

    private static Assembly Layer(string service, string layer) => Assembly.Load(Of(service, layer));

    private static void AssertNoDependency(Assembly assembly, string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();
        Assert.True(result.IsSuccessful, $"{assembly.GetName().Name} must not depend on {string.Join(", ", forbidden)}. {Describe(result)}");
    }

    private static string Describe(NetArchTest.Rules.TestResult result) => $"Failing types: {string.Join(", ", result.FailingTypeNames ?? [])}";
}
