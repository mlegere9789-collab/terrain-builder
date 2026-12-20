using System;
using Grasshopper.Kernel;

namespace Terra.Gh;

public sealed class TerraGhInfo : GH_AssemblyInfo
{
	public override string Name => "Terrain Builder";

	public override string Description => "Audited, verified LiDAR terrain: Source, Audit, AOI, Surface, Solid, Style, Build. Same parameters and verification data as the wizard.";

	public override Guid Id => new Guid("0a8e0f77-6e9d-4a4f-9b17-5d2d5a7f1c10");

	public override string AuthorName => "Terrain Builder";

	public override string Version => Terra.Core.ProductVersion.Short;
}
