namespace Terra.Core;

public sealed class DocumentOptions
{
	public bool GroupResult { get; set; } = true;


	public bool LockResult { get; set; }

	public bool OnlyWhenVerified { get; set; } = true;


	public bool AddLegend { get; set; }

	public bool AddScaleBar { get; set; }

	public bool AddNorthArrow { get; set; }

	public bool AddTitleBlock { get; set; }

	public string Title { get; set; } = "";


	public bool UseHistory { get; set; }

	public string AoiCurveId { get; set; } = "";


	public bool ZoomAfterBuild { get; set; } = true;

}
