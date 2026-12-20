namespace Terra.Pipeline.Guards;

public interface IBudget
{
	long MaxFaces { get; }

	long MaxMemoryBytes { get; }

	double MaxSeconds { get; }
}
