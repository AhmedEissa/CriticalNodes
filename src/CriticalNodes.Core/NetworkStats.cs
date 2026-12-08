namespace CriticalNodes.Core;

public sealed class NetworkStats
{
    public double AverageDegree { get; internal set; }
    public int LeafNodes { get; internal set; }
    public int CriticalGlobal { get; internal set; }
    public int NonCriticalGlobal { get; internal set; }
    public int IntermediateGlobal { get; internal set; }
    public int[] Critical { get; } = new int[3];
    public int[] NonCritical { get; } = new int[3];
    public int[] Intermediate { get; } = new int[3];
    public double[] Accuracy { get; } = new double[3];
}
