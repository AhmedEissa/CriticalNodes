using System.Diagnostics;
using CriticalNodes.Core;

public static class CoreTests
{
    public static void Run(Action<string, bool> check, string samples)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(samples);
        var defaults = new Network();
        check("core settings preserve Ring defaults", defaults.Settings.Width == 600
            && defaults.Settings.Height == 350 && defaults.Settings.NodeCount == 3 && defaults.Settings.Range == 100);
        check("core starts with an empty node list", defaults.Nodes.Count == 0);
        defaults.SetNodes([new Node(99, 10, 20, 30), new Node(-5, 40, 50, 60)]);
        check("SetNodes clones and renumbers one-based IDs", defaults.Nodes[0].Id == 1
            && defaults.Nodes[1].Id == 2 && defaults.Nodes[0].X == 10 && defaults.Nodes[1].Range == 60
            && defaults.Settings.NodeCount == 2);
        Node old = defaults.Nodes[0];
        defaults.SetNodes(defaults.Nodes);
        check("SetNodes accepts its own list", defaults.Nodes.Count == 2 && !ReferenceEquals(old, defaults.Nodes[0]));

        RunOriginalAssertions(check, samples);

        CheckCase(check, "empty", [], network =>
        {
            NetworkStats stats = network.Statistics();
            return stats.AverageDegree == 0 && stats.NonCriticalGlobal == 0
                && stats.Accuracy.SequenceEqual(new double[3]) && network.GetAllConnections().Count == 0;
        });
        CheckCase(check, "singleton", [new Node(50, 0, 0, 100)], network =>
        {
            Node node = network.Nodes[0];
            return !node.Connected && node.Degree == 0 && node.Hop1.Count == 0 && node.Hop3.Count == 0
                && network.Statistics().NonCriticalGlobal == 1 && network.Statistics().IntermediateGlobal == 1
                && network.Statistics().Accuracy.All(value => value == 100);
        });
        CheckCase(check, "triangle", [new Node(1, 0, 0, 100), new Node(2, 50, 0, 100), new Node(3, 25, 40, 100)],
            network => network.Nodes.All(node => node.Degree == 2 && !node.Critical && !node.Critical1
                && !node.Critical2 && !node.Critical3) && network.GetAllConnections().Count == 3);
        CheckCase(check, "chain", [new Node(1, 100, 100, 100), new Node(2, 200, 100, 100), new Node(3, 300, 100, 100)],
            network => network.Nodes.Select(node => node.Critical).SequenceEqual([false, true, false])
                && network.Nodes[1].Critical1 && network.Nodes[1].Critical2 && network.Nodes[1].Critical3
                && network.Statistics().LeafNodes == 2 && Math.Abs(network.Statistics().AverageDegree - 4.0 / 3) < 1e-12);
        CheckCase(check, "two disconnected triangles preserve non-Tarjan global behavior",
            [new Node(1, 0, 0, 20), new Node(2, 10, 0, 20), new Node(3, 5, 8, 20),
             new Node(4, 100, 0, 20), new Node(5, 110, 0, 20), new Node(6, 105, 8, 20)],
            network => network.Nodes.All(node => node.Critical && !node.Critical1 && !node.Critical2 && !node.Critical3)
                && network.Statistics().Accuracy.All(value => value == 0));
        CheckCase(check, "chain plus isolated node excludes the isolated node from global target",
            [new Node(1, 0, 0, 10), new Node(2, 10, 0, 10), new Node(3, 20, 0, 10), new Node(4, 500, 0, 10)],
            network => network.Nodes.Select(node => node.Critical).SequenceEqual([false, true, false, false]));
        CheckCase(check, "asymmetric ranges use source range and lower-index-only links",
            [new Node(1, 0, 0, 0), new Node(2, 10, 0, 0), new Node(3, 20, 0, 30)],
            network => network.Nodes[2].Hop1.SequenceEqual([1, 2]) && network.GetAllConnections().Count == 0
                && !network.Nodes[2].Critical && network.Nodes[2].Critical1
                && network.Nodes[2].Critical2 && network.Nodes[2].Critical3);
        CheckCase(check, "global counts reached endpoints even when their outgoing degree is zero",
            [new Node(1, 0, 0, 20), new Node(2, 10, 0, 0), new Node(3, 20, 0, 20)],
            network => network.Nodes[1].Degree == 0 && network.Nodes[0].Critical == true
                && network.Nodes[2].Critical == false && network.GetAllConnections().SequenceEqual([(1, 2), (1, 3)]));
        CheckCase(check, "zero range connects coincident coordinates",
            [new Node(1, 7, 9, 0), new Node(2, 7, 9, 0)],
            network => network.Nodes.All(node => node.Degree == 1 && !node.Critical));
        CheckCase(check, "negative range never connects even coincident coordinates",
            [new Node(1, 7, 9, -1), new Node(2, 7, 9, 0)],
            network => network.Nodes[0].Degree == 0 && network.Nodes[1].Hop1.SequenceEqual([1])
                && network.GetAllConnections().Count == 0);
        CheckCase(check, "inclusive range boundary and fractional coordinates",
            [new Node(1, 0.5, 0.5, 5), new Node(2, 3.5, 4.5, 4.999)],
            network => network.Nodes[0].Degree == 1 && network.Nodes[1].Degree == 0
                && network.GetAllConnections().SequenceEqual([(1, 2)]));

        // The independent reference intentionally retains original duplicates and
        // repeated edge scans. Keep randomized reference graphs small.
        var random = new Random(981723);
        bool randomizedMatches = true;
        for (int trial = 0; trial < 80; trial++)
        {
            int count = random.Next(0, 11);
            var nodes = new List<Node>();
            for (int i = 0; i < count; i++)
                nodes.Add(new Node(100 + i, random.Next(0, 8) * 10, random.Next(0, 8) * 10, random.Next(-1, 7) * 10));
            var network = new Network();
            network.SetNodes(nodes);
            network.Analyze();
            randomizedMatches &= MatchesOriginalReference(network);
        }
        check("80 deterministic asymmetric/disconnected graphs match original repeated-scan semantics", randomizedMatches);

        var reset = new Network();
        reset.SetNodes([new Node(1, 0, 0, 10), new Node(2, 10, 0, 10), new Node(3, 20, 0, 10)]);
        reset.Analyze();
        List<int> existingHopList = reset.Nodes[1].Hop2;
        foreach (Node node in reset.Nodes)
            node.Range = -1;
        reset.Analyze();
        check("reanalysis clears stale neighborhoods and every critical result", reset.Nodes.All(node => !node.Connected
            && node.Degree == 0 && !node.Critical && !node.Critical1 && !node.Critical2 && !node.Critical3
            && node.Hop1.Count == 0 && node.Hop2.Count == 0 && node.Hop3.Count == 0)
            && ReferenceEquals(existingHopList, reset.Nodes[1].Hop2));

        var randomA = new Network();
        var randomB = new Network();
        randomA.RandomLayout(12, 600, 350, 123.5, 42);
        randomB.RandomLayout(12, 600, 350, 123.5, 42);
        check("seeded layouts are deterministic and update settings", SameCoordinates(randomA.Nodes, randomB.Nodes)
            && randomA.Settings.NodeCount == 12 && randomA.Settings.Width == 600 && randomA.Settings.Height == 350
            && randomA.Settings.Range == 123.5 && randomA.Nodes.Select(node => node.Id).SequenceEqual(Enumerable.Range(1, 12)));
        check("sparse random layout respects 30-pixel margin and 45-pixel separation", randomA.Nodes.All(node =>
            node.X >= 30 && node.X <= 570 && node.Y >= 30 && node.Y <= 320) && HasSeparation(randomA.Nodes, 45));
        randomA.RandomLayout(4, 1, 1, 9, 123);
        check("tiny layout clamps spans and finishes after the attempt limit", randomA.Nodes.Count == 4
            && randomA.Nodes.All(node => node.X >= 30 && node.X <= 31 && node.Y >= 30 && node.Y <= 31));
        randomA.RandomLayout(0, 10, 20, 30, 1);
        check("zero-node random layout remains analyzable", randomA.Nodes.Count == 0 && randomA.Analyze().AverageDegree == 0);

        var dense = new Network();
        dense.SetNodes(Enumerable.Range(1, 300).Select(id => new Node(id, id % 20, id / 20, 1000)));
        var timer = Stopwatch.StartNew();
        NetworkStats denseStats = dense.Analyze();
        timer.Stop();
        check($"300-node dense analysis completes within 10 seconds ({timer.Elapsed.TotalMilliseconds:F0} ms)",
            timer.Elapsed < TimeSpan.FromSeconds(10));
        check("300-node dense graph has bounded deduplicated neighborhoods", dense.Nodes.All(node => node.Degree == 299
            && node.Hop1.Count == 299 && node.Hop2.Count == 299 && node.Hop3.Count == 299
            && node.Hop2.Distinct().Count() == 299 && node.Hop3.Distinct().Count() == 299
            && !node.Hop2.Contains(node.Id) && !node.Hop3.Contains(node.Id)));
        check("300-node complete graph results and statistics", dense.GetAllConnections().Count == 44850
            && denseStats.AverageDegree == 299 && denseStats.CriticalGlobal == 0 && denseStats.NonCriticalGlobal == 300
            && denseStats.LeafNodes == 0 && denseStats.Critical.All(value => value == 0)
            && denseStats.Intermediate.All(value => value == 300) && denseStats.Accuracy.All(value => value == 100));
    }

    private static void RunOriginalAssertions(Action<string, bool> check, string samples)
    {
        var network = new Network();
        List<Node> nodes = NetworkFiles.LoadDbf(Path.Combine(samples, "net0.dbf"));
        check("original: load net0.dbf", nodes.Count > 0);
        network.SetNodes(nodes);
        check("original: net0 has 3 nodes", network.Nodes.Count == 3);
        check("original: net0 node 3 = (300,100,100)", network.Nodes.Count == 3
            && network.Nodes[2].X == 300 && network.Nodes[2].Y == 100 && network.Nodes[2].Range == 100);
        NetworkStats stats = network.Analyze();
        check("original: net0 critical = [No,Yes,No]", network.Nodes.Select(node => node.Critical).SequenceEqual([false, true, false]));
        check("original: net0 leaf nodes = 2", stats.LeafNodes == 2);
        check("original: net0 critical count = 1", stats.CriticalGlobal == 1);
        check("original: net0 average degree rounds to 1.33", Math.Round(stats.AverageDegree, 2) == 1.33);
        check("original: net0 1-hop accuracy 100", stats.Accuracy[0] == 100);
        check("original: net1 has 7 nodes", NetworkFiles.LoadTxt(Path.Combine(samples, "net1.txt")).Count == 7);
        check("original: EXNET1 has 14 nodes", NetworkFiles.LoadTxt(Path.Combine(samples, "EXNET1.txt")).Count == 14);
        check("original: complex1 has 5 nodes", NetworkFiles.LoadTxt(Path.Combine(samples, "complex1.txt")).Count == 5);

        string temporary = Path.Combine(Path.GetTempPath(), "criticalnodes-core-" + Guid.NewGuid().ToString("N"));
        try
        {
            network.SetNodes(NetworkFiles.LoadTxt(Path.Combine(samples, "net1.txt")));
            NetworkFiles.SaveDbf(temporary + ".dbf", network.Nodes);
            List<Node> dbf = NetworkFiles.LoadDbf(temporary + ".dbf");
            check("original: DBF round trip identical", SameCoordinates(network.Nodes, dbf));
            NetworkFiles.SaveTxt(temporary + ".txt", network.Nodes);
            List<Node> txt = NetworkFiles.LoadTxt(temporary + ".txt");
            check("original: TXT round trip", txt.Count == 7 && txt[6].X == 150 && txt[6].Y == 50);
        }
        finally
        {
            File.Delete(temporary + ".dbf");
            File.Delete(temporary + ".txt");
        }
        foreach (string file in new[] { "net1.txt", "EXNET1.txt", "complex1.txt", "complex2.txt", "complex3.txt" })
        {
            network.SetNodes(NetworkFiles.LoadTxt(Path.Combine(samples, file)));
            network.Analyze();
            check("original: global critical matches brute force: " + file, MatchesOriginalBruteForce(network));
            check("independent repeated-scan reference: " + file, MatchesOriginalReference(network));
        }
    }

    private static void CheckCase(Action<string, bool> check, string name, IEnumerable<Node> nodes, Func<Network, bool> assertion)
    {
        var network = new Network();
        network.SetNodes(nodes);
        network.Analyze();
        check(name, assertion(network));
        check(name + ": original-semantics reference", MatchesOriginalReference(network));
    }

    private static bool SameCoordinates(IReadOnlyList<Node> a, IReadOnlyList<Node> b)
    {
        return a.Count == b.Count && Enumerable.Range(0, a.Count).All(i => a[i].X == b[i].X
            && a[i].Y == b[i].Y && a[i].Range == b[i].Range);
    }

    private static bool HasSeparation(List<Node> nodes, double minimum)
    {
        for (int a = 0; a < nodes.Count; a++)
        {
            for (int b = a + 1; b < nodes.Count; b++)
            {
                double dx = nodes[a].X - nodes[b].X;
                double dy = nodes[a].Y - nodes[b].Y;
                if (Math.Sqrt(dx * dx + dy * dy) < minimum)
                    return false;
            }
        }
        return true;
    }

    private static bool MatchesOriginalBruteForce(Network network)
    {
        int count = network.Nodes.Count;
        for (int skip = 0; skip < count; skip++)
        {
            int start = Enumerable.Range(0, count).FirstOrDefault(i => i != skip && network.Nodes[i].Degree > 0, -1);
            bool expected = false;
            if (start >= 0 && network.Nodes[skip].Degree > 1)
            {
                var seen = new bool[count];
                var stack = new Stack<int>();
                seen[start] = true;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int current = stack.Pop();
                    foreach (int id in network.Nodes[current].Hop1)
                    {
                        int neighbor = id - 1;
                        if (neighbor != skip && !seen[neighbor])
                        {
                            seen[neighbor] = true;
                            stack.Push(neighbor);
                        }
                    }
                }
                int reached = Enumerable.Range(0, count).Count(i => i != skip && network.Nodes[i].Degree > 0 && seen[i]);
                int total = Enumerable.Range(0, count).Count(i => i != skip && network.Nodes[i].Degree > 0);
                expected = reached < total;
            }
            if (network.Nodes[skip].Critical != expected)
                return false;
        }
        return true;
    }

    private static bool MatchesOriginalReference(Network network)
    {
        // Construct topology independently from coordinates, never from the
        // translated model's neighbors or its traversal implementation.
        int count = network.Nodes.Count;
        var hop1 = new List<int>[count];
        var hop2 = new List<int>[count];
        var hop3 = new List<int>[count];
        var links = new List<(int A, int B)>();
        for (int x = 0; x < count; x++)
        {
            hop1[x] = [];
            for (int other = 0; other < count; other++)
            {
                if (other == x)
                    continue;
                double dx = network.Nodes[other].X - network.Nodes[x].X;
                double dy = network.Nodes[other].Y - network.Nodes[x].Y;
                if (Math.Sqrt(Math.Pow(dx, 2) + Math.Pow(dy, 2)) <= network.Nodes[x].Range)
                {
                    hop1[x].Add(other + 1);
                    if (other > x)
                        links.Add((x + 1, other + 1));
                }
            }
        }
        for (int x = 0; x < count; x++)
            hop2[x] = ExpandOriginal(hop1[x], x + 1, hop1);
        for (int x = 0; x < count; x++)
            hop3[x] = ExpandOriginal(hop2[x], x + 1, hop1);

        int connected = hop1.Count(neighbors => neighbors.Count > 0);
        var results = new bool[count][];
        for (int x = 0; x < count; x++)
        {
            results[x] = new bool[4];
            if (hop1[x].Count > 1)
            {
                results[x][0] = ScanOriginalLinks(links, x + 1, null).Count < connected - 1;
                results[x][1] = ScanOriginalLinks(links, x + 1, hop1[x]).Count < hop1[x].Count;
                results[x][2] = ScanOriginalLinks(links, x + 1, hop2[x]).Count(id => hop1[x].Contains(id)) < hop1[x].Count;
                results[x][3] = ScanOriginalLinks(links, x + 1, hop3[x]).Count(id => hop1[x].Contains(id)) < hop1[x].Count;
            }
            Node node = network.Nodes[x];
            if (node.Id != x + 1 || node.Degree != hop1[x].Count || node.Connected != (hop1[x].Count > 0)
                || !node.Hop1.SequenceEqual(hop1[x]) || !node.Hop2.SequenceEqual(hop2[x].Distinct())
                || !node.Hop3.SequenceEqual(hop3[x].Distinct())
                || !new[] { node.Critical, node.Critical1, node.Critical2, node.Critical3 }.SequenceEqual(results[x]))
                return false;
        }
        if (!network.GetAllConnections().SequenceEqual(links))
            return false;
        NetworkStats stats = network.Statistics();
        int leaves = hop1.Count(neighbors => neighbors.Count == 1);
        int global = results.Count(result => result[0]);
        double average = count == 0 ? 0 : (double)hop1.Sum(neighbors => neighbors.Count) / count;
        if (stats.AverageDegree != average || stats.LeafNodes != leaves || stats.CriticalGlobal != global
            || stats.NonCriticalGlobal != count - global || stats.IntermediateGlobal != count - global - leaves
            || stats.Critical.Length != 3 || stats.NonCritical.Length != 3 || stats.Intermediate.Length != 3 || stats.Accuracy.Length != 3)
            return false;
        for (int h = 0; h < 3; h++)
        {
            int critical = results.Count(result => result[h + 1]);
            double accuracy = count == 0 ? 0 : (double)results.Count(result => result[0] == result[h + 1]) / count * 100;
            if (stats.Critical[h] != critical || stats.NonCritical[h] != count - critical
                || stats.Intermediate[h] != count - critical - leaves || stats.Accuracy[h] != accuracy)
                return false;
        }
        return true;
    }

    private static List<int> ExpandOriginal(List<int> source, int self, List<int>[] direct)
    {
        var result = new List<int>();
        foreach (int neighbor in source)
        {
            result.Add(neighbor);
            foreach (int next in direct[neighbor - 1])
            {
                if (next != self)
                    result.Add(next);
            }
        }
        return result;
    }

    private static List<int> ScanOriginalLinks(List<(int A, int B)> links, int skip, List<int>? subset)
    {
        var active = new List<int>();
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach ((int a, int b) in links)
            {
                if (a == skip || b == skip || (subset is not null && (!subset.Contains(a) || !subset.Contains(b))))
                    continue;
                if (active.Count == 0)
                {
                    active.Add(a);
                    active.Add(b);
                    changed = true;
                }
                else
                {
                    bool foundA = active.Contains(a);
                    bool foundB = active.Contains(b);
                    if (foundA && !foundB)
                    {
                        active.Add(b);
                        changed = true;
                    }
                    if (foundB && !foundA)
                    {
                        active.Add(a);
                        changed = true;
                    }
                }
            }
        }
        return active;
    }
}
