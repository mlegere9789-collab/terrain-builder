namespace Terra.Core;

public sealed class MeshQualityOptions
{
	public bool RemoveDegenerate { get; set; }

	public bool UnifyNormals { get; set; }

	public bool WeldExact { get; set; }

	public double DegenerateArea { get; set; }

	public bool Any
	{
		get
		{
			if (!RemoveDegenerate && !UnifyNormals)
			{
				return WeldExact;
			}
			return true;
		}
	}
}
