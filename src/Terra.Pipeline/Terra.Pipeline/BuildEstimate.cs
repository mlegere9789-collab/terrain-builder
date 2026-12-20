namespace Terra.Pipeline;

public sealed record BuildEstimate(long Nodes, long Vertices, long TopFaces, long TotalFaces, long PeakMemoryBytes, double Seconds, bool Exact, long FacesLow, long FacesHigh, string Basis)
{
	public double MemoryMB => (double)PeakMemoryBytes / 1048576.0;

	public override string ToString()
	{
		return System.FormattableString.Invariant($"{Nodes:N0} nodes, {(Exact ? "" : "about ")}{TotalFaces:N0} faces ({Vertices:N0} vertices), about {MemoryMB:F0} MB, about {Seconds:F1} s [{Basis}]");
	}
}
