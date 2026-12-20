using System;

namespace Terra.Core;

public sealed class RecentEntry
{
	public RecentKind Kind { get; set; }

	public string Path { get; set; } = "";


	public string Title { get; set; } = "";


	public DateTime LastUsedUtc { get; set; }

	public int UseCount { get; set; }

	public bool Pinned { get; set; }
}
