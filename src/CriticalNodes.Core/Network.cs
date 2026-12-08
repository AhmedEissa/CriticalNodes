namespace CriticalNodes.Core;

public sealed class Network
{
    public List<Node> Nodes { get; } = [];
    public NetworkSettings Settings { get; } = new();

    public void SetNodes(IEnumerable<Node> nodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);
        // Materialize before clearing: SetNodes(Nodes) must also work.
        var replacements = new List<Node>();
        foreach (Node node in nodes)
        {
            ArgumentNullException.ThrowIfNull(node);
            replacements.Add(new Node(replacements.Count + 1, node.X, node.Y, node.Range));
        }
        Nodes.Clear();
        Nodes.AddRange(replacements);
        Settings.NodeCount = Nodes.Count;
    }

    public void RandomLayout(int count, int width, int height, double range, int? seed = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var random = seed.HasValue ? new Random(seed.Value) : new Random();
        const int margin = 30;
        long spanX = Math.Max(1L, (long)width - 2 * margin);
        long spanY = Math.Max(1L, (long)height - 2 * margin);
        Nodes.Clear();
        for (int id = 1; id <= count; id++)
        {
            double x = margin;
            double y = margin;
            for (int attempt = 0; attempt < 300; attempt++)
            {
                // Ring random(n) includes both 0 and n.
                x = margin + random.NextInt64(spanX + 1);
                y = margin + random.NextInt64(spanY + 1);
                bool free = true;
                foreach (Node existing in Nodes)
                {
                    double dx = existing.X - x;
                    double dy = existing.Y - y;
                    if (Math.Sqrt(dx * dx + dy * dy) < 45)
                    {
                        free = false;
                        break;
                    }
                }
                if (free)
                    break;
            }
            // Like the original, retain the last candidate after 300 attempts.
            Nodes.Add(new Node(id, x, y, range));
        }
        Settings.NodeCount = count;
        Settings.Width = width;
        Settings.Height = height;
        Settings.Range = range;
    }

    public List<(int A, int B)> GetAllConnections()
    {
        var connections = new List<(int A, int B)>();
        for (int i = 0; i < Nodes.Count; i++)
        {
            foreach (int neighbor in Nodes[i].Hop1)
            {
                // Reverse-only outgoing links are deliberately NOT included.
                if (neighbor > i + 1)
                    connections.Add((i + 1, neighbor));
            }
        }
        return connections;
    }

    public NetworkStats Analyze()
    {
        FindNeighbors();
        int count = Nodes.Count;
        if (count == 0)
            return Statistics();

        List<(int A, int B)> connections = GetAllConnections();
        var adjacency = new List<int>[count];
        for (int i = 0; i < count; i++)
            adjacency[i] = [];
        foreach ((int a, int b) in connections)
        {
            adjacency[a - 1].Add(b - 1);
            adjacency[b - 1].Add(a - 1);
        }

        // Reuse traversal storage; stamps avoid clearing a visited array per BFS.
        var visited = new int[count];
        var queue = new int[count];
        int stamp = 0;
        int connectedCount = Nodes.Count(node => node.Degree > 0);
        for (int i = 0; i < count; i++)
        {
            if (Nodes[i].Degree > 1)
            {
                Nodes[i].Critical = !ReachesRequiredCount(i, null, null, connectedCount - 1,
                    connections, adjacency, visited, queue, ++stamp);
            }
        }

        DetermineWiderHops(useThreeHops: false);
        DetermineWiderHops(useThreeHops: true);
        for (int i = 0; i < count; i++)
        {
            Node node = Nodes[i];
            if (node.Degree <= 1)
                continue;
            bool[] direct = Membership(node.Hop1, count);
            node.Critical1 = !ReachesRequiredCount(i, direct, null, node.Degree,
                connections, adjacency, visited, queue, ++stamp);
            node.Critical2 = !ReachesRequiredCount(i, Membership(node.Hop2, count), direct, node.Degree,
                connections, adjacency, visited, queue, ++stamp);
            node.Critical3 = !ReachesRequiredCount(i, Membership(node.Hop3, count), direct, node.Degree,
                connections, adjacency, visited, queue, ++stamp);
        }
        return Statistics();
    }

    private void FindNeighbors()
    {
        foreach (Node node in Nodes)
            node.ResetResults();
        for (int i = 0; i < Nodes.Count; i++)
        {
            Node source = Nodes[i];
            for (int j = 0; j < Nodes.Count; j++)
            {
                if (i == j)
                    continue;
                double dx = Nodes[j].X - source.X;
                double dy = Nodes[j].Y - source.Y;
                // Do not square Range: negative ranges must retain original behavior.
                if (Math.Sqrt(dx * dx + dy * dy) <= source.Range)
                    source.Hop1.Add(j + 1);
            }
            source.Degree = source.Hop1.Count;
            source.Connected = source.Degree > 0;
        }
    }

    private void DetermineWiderHops(bool useThreeHops)
    {
        for (int i = 0; i < Nodes.Count; i++)
        {
            Node node = Nodes[i];
            List<int> source = useThreeHops ? node.Hop2 : node.Hop1;
            List<int> target = useThreeHops ? node.Hop3 : node.Hop2;
            var included = new bool[Nodes.Count];
            target.Clear();
            foreach (int neighbor in source)
            {
                AddOnce(neighbor);
                foreach (int next in Nodes[neighbor - 1].Hop1)
                {
                    if (next != i + 1)
                        AddOnce(next);
                }
            }

            void AddOnce(int id)
            {
                if (!included[id - 1])
                {
                    included[id - 1] = true;
                    target.Add(id);
                }
            }
        }
    }

    private static bool[] Membership(List<int> ids, int count)
    {
        var membership = new bool[count];
        foreach (int id in ids)
            membership[id - 1] = true;
        return membership;
    }

    private static bool ReachesRequiredCount(int skip, bool[]? subset, bool[]? countOnly, int required,
        List<(int A, int B)> connections, List<int>[] adjacency, int[] visited, int[] queue, int stamp)
    {
        if (required <= 0)
            return true;

        int firstA = -1;
        int firstB = -1;
        // Starting from the first surviving eligible EDGE is essential for parity
        // on disconnected and asymmetric inputs. Starting at a node or using
        // articulation points would change the original CheckNodes answer.
        foreach ((int a, int b) in connections)
        {
            int ai = a - 1;
            int bi = b - 1;
            if (ai == skip || bi == skip || (subset is not null && (!subset[ai] || !subset[bi])))
                continue;
            firstA = ai;
            firstB = bi;
            break;
        }
        if (firstA < 0)
            return false;

        int head = 0;
        int tail = 2;
        queue[0] = firstA;
        queue[1] = firstB;
        visited[firstA] = stamp;
        visited[firstB] = stamp;
        int reached = (countOnly is null || countOnly[firstA] ? 1 : 0)
                    + (countOnly is null || countOnly[firstB] ? 1 : 0);
        if (reached >= required)
            return true;
        while (head < tail)
        {
            int current = queue[head++];
            foreach (int next in adjacency[current])
            {
                if (next == skip || visited[next] == stamp || (subset is not null && !subset[next]))
                    continue;
                visited[next] = stamp;
                queue[tail++] = next;
                if (countOnly is null || countOnly[next])
                {
                    reached++;
                    // All callers compare only against a threshold, so it is
                    // equivalent to stop once that threshold has been reached.
                    if (reached >= required)
                        return true;
                }
            }
        }
        return false;
    }

    public NetworkStats Statistics()
    {
        var stats = new NetworkStats();
        if (Nodes.Count == 0)
            return stats;
        long degrees = 0;
        var accurate = new int[3];
        foreach (Node node in Nodes)
        {
            if (node.Degree == 1)
                stats.LeafNodes++;
            if (node.Critical)
                stats.CriticalGlobal++;
            else
                stats.NonCriticalGlobal++;
            bool[] results = [node.Critical1, node.Critical2, node.Critical3];
            for (int hop = 0; hop < 3; hop++)
            {
                if (results[hop])
                    stats.Critical[hop]++;
                else
                    stats.NonCritical[hop]++;
                if (results[hop] == node.Critical)
                    accurate[hop]++;
            }
            degrees += node.Degree;
        }
        stats.IntermediateGlobal = stats.NonCriticalGlobal - stats.LeafNodes;
        for (int hop = 0; hop < 3; hop++)
        {
            stats.Intermediate[hop] = stats.NonCritical[hop] - stats.LeafNodes;
            stats.Accuracy[hop] = (double)accurate[hop] / Nodes.Count * 100;
        }
        stats.AverageDegree = (double)degrees / Nodes.Count;
        return stats;
    }
}
