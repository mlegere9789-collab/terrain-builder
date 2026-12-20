using System.Collections.Generic;

namespace Terra.RhinoBuild;

public sealed record StampInfo(string JobId, string SourceHashes, string Mode, string MaxError, string Rule, string Exaggeration, string Status, string Attribution)
{
	public static StampInfo Unlinked => Minimal("unlinked");

	public static StampInfo Minimal(string jobId)
	{
		return new StampInfo(jobId, "", "", "", "", "", "UNVERIFIED", "");
	}

	public IReadOnlyDictionary<string, string> ToValues()
	{
		return new Dictionary<string, string>
		{
			["Terra.JobId"] = JobId,
			["Terra.SourceHashes"] = SourceHashes,
			["Terra.Mode"] = Mode,
			["Terra.MaxError"] = MaxError,
			["Terra.DiagonalRule"] = Rule,
			["Terra.Exaggeration"] = Exaggeration,
			["Terra.Verification"] = Status,
			["Terra.Attribution"] = Attribution
		};
	}
}
