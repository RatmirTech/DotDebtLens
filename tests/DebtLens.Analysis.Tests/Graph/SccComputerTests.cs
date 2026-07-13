using DebtLens.Analysis.Graph;
using DebtLens.Core.Graph;
using Xunit;

namespace DebtLens.Analysis.Tests.Graph;

public class SccComputerTests
{
    [Fact]
    public void Method_level_mutual_recursion_across_two_types_produces_all_three_levels()
    {
        var nodeA = MakeMethod("M:A.Foo", "T:A", "ProjX");
        var nodeB = MakeMethod("M:B.Bar", "T:B", "ProjY");
        var edges = new List<Edge>
        {
            new("M:A.Foo", "M:B.Bar", EdgeKind.Calls, null, [], null, []),
            new("M:B.Bar", "M:A.Foo", EdgeKind.Calls, null, [], null, []),
        };
        var graph = new ClfgGraph([nodeA, nodeB], edges, [], [], []);

        var components = SccComputer.Compute(graph);

        var expectedMethods = new List<string> { "M:A.Foo", "M:B.Bar" };
        var expectedTypes = new List<string> { "T:A", "T:B" };
        var expectedProjects = new List<string> { "PRJ:ProjX", "PRJ:ProjY" };

        Assert.Contains(components, c => c.Level == ComponentLevel.Method && c.Members.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expectedMethods));
        Assert.Contains(components, c => c.Level == ComponentLevel.Type && c.Members.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expectedTypes));
        Assert.Contains(components, c => c.Level == ComponentLevel.Project && c.Members.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expectedProjects));
    }

    [Fact]
    public void Self_recursive_method_produces_no_components_at_any_level()
    {
        var node = MakeMethod("M:A.Foo", "T:A", "ProjX");
        var edges = new List<Edge> { new("M:A.Foo", "M:A.Foo", EdgeKind.Calls, null, [], null, []) };
        var graph = new ClfgGraph([node], edges, [], [], []);

        var components = SccComputer.Compute(graph);

        Assert.Empty(components);
    }

    [Fact]
    public void Two_methods_calling_each_other_within_the_same_type_is_a_method_cycle_but_not_a_type_cycle()
    {
        var nodeA = MakeMethod("M:A.Foo", "T:A", "ProjX");
        var nodeB = MakeMethod("M:A.Bar", "T:A", "ProjX");
        var edges = new List<Edge>
        {
            new("M:A.Foo", "M:A.Bar", EdgeKind.Calls, null, [], null, []),
            new("M:A.Bar", "M:A.Foo", EdgeKind.Calls, null, [], null, []),
        };
        var graph = new ClfgGraph([nodeA, nodeB], edges, [], [], []);

        var components = SccComputer.Compute(graph);

        Assert.Contains(components, c => c.Level == ComponentLevel.Method);
        Assert.DoesNotContain(components, c => c.Level == ComponentLevel.Type);
        Assert.DoesNotContain(components, c => c.Level == ComponentLevel.Project);
    }

    [Fact]
    public void Non_calls_edges_do_not_participate_in_cycle_detection()
    {
        var nodeA = MakeMethod("M:A.Foo", "T:A", "ProjX");
        var nodeB = MakeMethod("M:B.Bar", "T:B", "ProjY");
        var edges = new List<Edge>
        {
            new("M:A.Foo", "M:B.Bar", EdgeKind.Reads, null, [], null, []),
            new("M:B.Bar", "M:A.Foo", EdgeKind.Writes, null, [], null, []),
        };
        var graph = new ClfgGraph([nodeA, nodeB], edges, [], [], []);

        var components = SccComputer.Compute(graph);

        Assert.Empty(components);
    }

    private static Node MakeMethod(string id, string declaringType, string project) =>
        new(id, NodeKind.Method, id, declaringType, project, [], [], ObsoleteInfo.NotObsolete, null, Accessibility.Public, null);
}
