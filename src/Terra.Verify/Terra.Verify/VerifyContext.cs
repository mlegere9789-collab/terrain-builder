using System.Collections.Generic;
using Terra.Core;

namespace Terra.Verify;

public sealed class VerifyContext
{
	public string Mode { get; init; } = "EXACT";


	/// <summary>The credit of the data (Verify.EffectiveAttribution()): decides whose published accuracy figures a report may quote.</summary>
	public string Attribution { get; init; } = "";


	public double Tolerance { get; init; }

	public double PrecisionTolerance { get; init; }

	public double MaxError { get; init; }

	public double? PlacementDeviation { get; init; }

	public ISet<(int col, int row)>? FilledNodes { get; init; }

	public double Slack { get; init; }

	public bool? SeamsExact { get; init; }

	public bool SeamRatioOk { get; init; } = true;


	public string SeamDetail { get; init; } = "";


	public long NodataNodes { get; init; }

	public long NodataFilled { get; init; }

	public bool ExaggerationStamped { get; init; }

	public string? PreviousHash { get; init; }

	public bool ProductIsGround { get; init; } = true;


	public string Product { get; init; } = "MNT";


	public bool ExpectGenusZero { get; init; } = true;


	public int? TerrainTriangleCount { get; init; }

	public ToleranceMap? Tolerances { get; init; }

	public IReadOnlyList<BreakPath>? BreakPaths { get; init; }

	public GridWindow? BreakWindow { get; init; }

	public IReadOnlyList<string>? ExtraNotes { get; init; }

	public IReadOnlyList<ReportTable>? ExtraTables { get; init; }

	public double ExtraTopArea { get; init; }

	public bool SnapToNodes { get; init; } = true;


	public SolidSpec? Base { get; init; }
}
