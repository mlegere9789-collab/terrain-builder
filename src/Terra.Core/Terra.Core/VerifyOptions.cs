namespace Terra.Core;

public sealed class VerifyOptions
{
	public const long DefaultRebuildCheckMaxNodes = 1000000L;

	public RebuildCheck RebuildCheck { get; set; }

	public long RebuildCheckMaxNodes { get; set; } = 1000000L;


	public bool AfterBuild { get; set; } = true;


	public double Tolerance { get; set; }

	/// <summary>Credit of the data, written into reports and exports. Empty = taken from the data's provenance when it is recognised (the audit item A-16 says what happens).</summary>
	public string Attribution { get; set; } = "";


	public string[] ReverifyExports { get; set; } = new string[3] { "dxf", "step", "3dm" };


	public string ReportFormat { get; set; } = "html,pdf";


	public bool OpenReport { get; set; } = true;


	public bool ReverifyAllBuiltIn { get; set; } = true;


	public LogLevel LogLevel { get; set; } = LogLevel.Information;

}
