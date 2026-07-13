namespace DebtLens.Analysis.Graph;

/// <summary>
/// Iterative Tarjan's SCC over an arbitrary string-keyed directed graph (ROADMAP-post-mvp.md 0.2 item
/// 4). Iterative, not recursive: a real call graph can have chains far deeper than the default stack
/// would tolerate. Result order is deterministic - components are numbered by the order their root
/// finishes popping (Tarjan's own DFS order over a fixed input iteration order), and members within a
/// component are sorted ordinally by the caller if a stable output is needed (this type doesn't sort -
/// see SccComputer).
/// </summary>
public static class TarjanScc
{
    public static IReadOnlyList<IReadOnlyList<string>> FindComponents(IReadOnlyDictionary<string, List<string>> adjacency)
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowLink = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var components = new List<IReadOnlyList<string>>();
        var nextIndex = 0;

        // Nodes that only appear as an edge target (never as a key) still need a component of their
        // own - collect the full vertex set up front rather than relying on adjacency.Keys alone.
        var vertices = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (from, tos) in adjacency)
        {
            vertices.Add(from);
            foreach (var to in tos)
            {
                vertices.Add(to);
            }
        }

        foreach (var start in vertices)
        {
            if (index.ContainsKey(start))
            {
                continue;
            }

            StrongConnect(start);
        }

        return components;

        void StrongConnect(string root)
        {
            // (node, next child index to visit) - simulates recursion explicitly so depth is bounded by heap, not thread stack.
            var work = new Stack<(string Node, int ChildIndex)>();
            work.Push((root, 0));
            index[root] = nextIndex;
            lowLink[root] = nextIndex;
            nextIndex++;
            stack.Push(root);
            onStack.Add(root);

            while (work.Count > 0)
            {
                var (node, childIndex) = work.Pop();
                var neighbors = adjacency.TryGetValue(node, out var list) ? list : [];

                var i = childIndex;
                var resumed = false;
                for (; i < neighbors.Count; i++)
                {
                    var neighbor = neighbors[i];
                    if (!index.TryGetValue(neighbor, out var neighborIndex))
                    {
                        work.Push((node, i + 1));
                        index[neighbor] = nextIndex;
                        lowLink[neighbor] = nextIndex;
                        nextIndex++;
                        stack.Push(neighbor);
                        onStack.Add(neighbor);
                        work.Push((neighbor, 0));
                        resumed = true;
                        break;
                    }

                    if (onStack.Contains(neighbor))
                    {
                        lowLink[node] = Math.Min(lowLink[node], index[neighbor]);
                    }
                }

                if (resumed)
                {
                    continue;
                }

                if (work.Count > 0)
                {
                    var (parent, _) = work.Peek();
                    lowLink[parent] = Math.Min(lowLink[parent], lowLink[node]);
                }

                if (lowLink[node] == index[node])
                {
                    var component = new List<string>();
                    string member;
                    do
                    {
                        member = stack.Pop();
                        onStack.Remove(member);
                        component.Add(member);
                    } while (!string.Equals(member, node, StringComparison.Ordinal));

                    components.Add(component);
                }
            }
        }
    }
}
