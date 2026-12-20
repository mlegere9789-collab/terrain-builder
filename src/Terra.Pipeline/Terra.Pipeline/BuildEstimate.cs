using Terra.Core;

namespace Terra.Pipeline;

public sealed record BuildEstimate(long Nodes, long Vertices, long TopFaces, long TotalFaces, long PeakMemoryBytes, double Seconds, bool Exact, long FacesLow, long FacesHigh, string Basis)
{
	public double MemoryMB => (double)PeakMemoryBytes / 1048576.0;

	/// <summary>The sentence in the language of the person (the wizard and the commands of Rhino); <see cref="ToString"/> is the English line of the command-line tool.</summary>
	public string Describe(bool french)
	{
		return EstimateText.Describe(this, french);
	}

	public override string ToString()
	{
		return Localization.French ? System.FormattableString.Invariant($"{Nodes:N0} nœuds, {(Exact ? "" : "environ ")}{TotalFaces:N0} faces ({Vertices:N0} sommets), environ {MemoryMB:F0} Mo, environ {Seconds:F1} s [{Basis}]") : System.FormattableString.Invariant($"{Nodes:N0} nodes, {(Exact ? "" : "about ")}{TotalFaces:N0} faces ({Vertices:N0} vertices), about {MemoryMB:F0} MB, about {Seconds:F1} s [{Basis}]");
	}
}
