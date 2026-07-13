using DebtLens.Analysis.Graph;
using Xunit;

namespace DebtLens.Analysis.Tests.Graph;

public class TarjanSccTests
{
    [Fact]
    public void Two_node_cycle_is_a_single_component()
    {
        var adjacency = new Dictionary<string, List<string>>
        {
            ["A"] = ["B"],
            ["B"] = ["A"],
        };

        var components = TarjanScc.FindComponents(adjacency);

        var component = Assert.Single(components);
        Assert.Equal(["A", "B"], component.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Node_with_no_cycle_is_its_own_singleton_component()
    {
        var adjacency = new Dictionary<string, List<string>>
        {
            ["A"] = ["B"],
            ["B"] = ["C"],
        };

        var components = TarjanScc.FindComponents(adjacency);

        Assert.Equal(3, components.Count);
        Assert.All(components, c => Assert.Single(c));
    }

    [Fact]
    public void Self_loop_is_its_own_component()
    {
        var adjacency = new Dictionary<string, List<string>> { ["A"] = ["A"] };

        var components = TarjanScc.FindComponents(adjacency);

        var component = Assert.Single(components);
        Assert.Equal(["A"], component);
    }

    [Fact]
    public void Three_node_cycle_plus_a_disjoint_edge_are_separate_components()
    {
        var adjacency = new Dictionary<string, List<string>>
        {
            ["A"] = ["B"],
            ["B"] = ["C"],
            ["C"] = ["A"],
            ["D"] = ["E"],
        };

        var components = TarjanScc.FindComponents(adjacency)
            .Select(c => c.OrderBy(x => x, StringComparer.Ordinal).ToList())
            .OrderBy(c => c[0], StringComparer.Ordinal)
            .ToList();

        Assert.Equal(3, components.Count);
        Assert.Equal(["A", "B", "C"], components[0]);
        Assert.Equal(["D"], components[1]);
        Assert.Equal(["E"], components[2]);
    }

    [Fact]
    public void Deep_chain_does_not_overflow_the_stack()
    {
        var adjacency = new Dictionary<string, List<string>>();
        for (var i = 0; i < 20_000; i++)
        {
            adjacency[$"n{i}"] = [$"n{i + 1}"];
        }

        var components = TarjanScc.FindComponents(adjacency);

        Assert.Equal(20_001, components.Count);
        Assert.All(components, c => Assert.Single(c));
    }
}
