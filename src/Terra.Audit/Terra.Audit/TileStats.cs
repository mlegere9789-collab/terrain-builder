namespace Terra.Audit;

public sealed record TileStats(long Valid, long NodataCount, long NanCount, float Min, float Max, double Mean, (int c0, int r0, int c1, int r1)? NodataBox, long Spikes, long FlatNearZero)
{
	public byte[]? NodataBits { get; init; }

	public FlatAreaInfo? FlatAreas { get; init; }
}
