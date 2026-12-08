namespace CriticalNodes.Core;

public sealed class Node
{
    public Node(int id, double x, double y, double range)
    {
        Id = id;
        X = x;
        Y = y;
        Range = range;
    }

    public int Id { get; }
    public double X { get; set; }
    public double Y { get; set; }
    public double Range { get; set; }
    public bool Connected { get; internal set; }
    public int Degree { get; internal set; }
    public bool Critical { get; internal set; }
    public bool Critical1 { get; internal set; }
    public bool Critical2 { get; internal set; }
    public bool Critical3 { get; internal set; }
    public List<int> Hop1 { get; } = [];
    public List<int> Hop2 { get; } = [];
    public List<int> Hop3 { get; } = [];

    internal void ResetResults()
    {
        Connected = false;
        Degree = 0;
        Critical = false;
        Critical1 = false;
        Critical2 = false;
        Critical3 = false;
        Hop1.Clear();
        Hop2.Clear();
        Hop3.Clear();
    }
}
