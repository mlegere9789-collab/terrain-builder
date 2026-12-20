using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainAbout : TerraCommand
{
	public override string EnglishName => "TerrainAbout";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine($"Terrain Builder {Terra.Core.ProductVersion.Short} - Rhino {RhinoApp.Version} - {TerraPlugin.RuntimeDescription}");
		StartupReport.PrintSigningLine();
		RhinoApp.WriteLine("Source credit: written from the provenance of your data (the provider you chose in TerrainProviders, or the credit you set in Verify > Attribution); no provider is assumed. No telemetry. The network is used only on request and only after you switched on online access: the data finder (TerrainProviders / terra tiles), the IGN tile download assistant (TerrainDownload / terra download) and the optional online place search (TerrainLocate Online / terra lookup --online: the place name is sent to OpenStreetMap Nominatim). terra serve is a local service: it listens on 127.0.0.1 unless --allow-remote is given.");
		RhinoApp.WriteLine("Third-party: RhinoCommon and Eto (McNeel, MIT). See THIRD-PARTY-NOTICES.md. The terrain model reproduces supplied data and is not more accurate than its source.");
		return (Result)0;
	}
}
