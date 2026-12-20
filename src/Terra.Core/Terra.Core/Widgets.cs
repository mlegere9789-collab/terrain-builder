using System.Collections.Generic;

namespace Terra.Core;

public static class Widgets
{
	public const string Files = "files";

	public const string Photos = "photos";

	public const string AuditSummary = "audit-summary";

	public const string Map = "map";

	public const string Shapes = "shapes";

	public const string SavedAreas = "saved-areas";

	public const string Areas = "areas";

	public const string Zones = "zones";

	public const string Redetail = "redetail";

	public const string Sections = "sections";

	public const string BreakLines = "breaklines";

	public const string Summary = "summary";

	public const string Estimate = "estimate";

	public const string Build = "build";

	public const string Verification = "verification";

	public const string Export = "export";

	public const string Report = "report";

	public const string QuickData = "quick-data";

	public const string QuickArea = "quick-area";

	public const string QuickGoal = "quick-goal";

	public const string QuickDetail = "quick-detail";

	public const string QuickEstimate = "quick-estimate";

	public const string QuickBuild = "quick-build";

	public static readonly IReadOnlyList<string> All = new string[23]
	{
		"files", "photos", "audit-summary", "map", "shapes", "saved-areas", "areas", "zones", "redetail", "sections",
		"breaklines", "summary", "estimate", "build", "verification", "export", "report", "quick-data", "quick-area", "quick-goal",
		"quick-detail", "quick-estimate", "quick-build"
	};
}
