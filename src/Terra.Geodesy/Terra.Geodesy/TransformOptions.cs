namespace Terra.Geodesy;

public sealed class TransformOptions
{
	public bool AuthorityAxisOrder { get; set; }

	public bool AllowBallpark { get; set; }

	public bool PreferGridShifts { get; set; }

	public IHeightModel? HeightModel { get; set; }
}
