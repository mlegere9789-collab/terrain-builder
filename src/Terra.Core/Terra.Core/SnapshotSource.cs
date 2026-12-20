using System;
using System.Collections.Generic;

namespace Terra.Core;

public sealed class SnapshotSource : IElevationSource
{
	private readonly float[] _v;

	public GridInfo Info { get; }

	public SourceProvenance Provenance { get; }

	public string Sha256 { get; }

	public int OriginalCol0 { get; }

	public int OriginalRow0 { get; }

	public IReadOnlyList<string> OriginalSourceHashes { get; }

	public float[] Values => _v;

	public string? Credit { get; init; }

	internal SnapshotSource(GridInfo info, float[] v, string sha, int col0, int row0, IReadOnlyList<string> hashes)
	{
		Info = info;
		_v = v;
		Sha256 = sha;
		OriginalCol0 = col0;
		OriginalRow0 = row0;
		OriginalSourceHashes = hashes;
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		for (int i = 0; i < hashes.Count; i++)
		{
			dictionary[$"original.sha256.{i}"] = hashes[i];
		}
		Provenance = new SourceProvenance(new string[1] { "snapshot:" + sha.Substring(0, 12) }, new string[1] { sha }, dictionary);
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count)
		{
			throw new ArgumentException("destination too small");
		}
		for (int i = 0; i < w.Rows; i++)
		{
			for (int j = 0; j < w.Cols; j++)
			{
				int num = w.Col0 + j;
				int num2 = w.Row0 + i;
				dest[i * w.Cols + j] = ((num >= 0 && num2 >= 0 && num < Info.Cols && num2 < Info.Rows) ? _v[(long)num2 * (long)Info.Cols + num] : Info.NoData);
			}
		}
	}
}
