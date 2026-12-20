using Rhino;
using Rhino.Commands;

namespace Terra.Plugin;

public sealed class TerrainAbout : TerraCommand
{
	public override string EnglishName => "TerrainAbout";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		RhinoApp.WriteLine($"Terrain Builder (working title) {"1.0.0"} - Rhino {RhinoApp.Version} - {TerraPlugin.RuntimeDescription}");
		RhinoApp.WriteLine("Elevation source credit: IGN - Programme LiDAR HD, Licence Ouverte / Etalab 2.0. No telemetry. The network is used only on request: the IGN tile download assistant (TerrainDownload / terra download: it asks the IGN tile index which tiles meet your area, then fetches the tiles you confirm) and the optional online place search (TerrainLocate Online / terra lookup --online: the place name is sent to OpenStreetMap Nominatim). terra serve is a local service: it listens on 127.0.0.1 unless --allow-remote is given.");
		RhinoApp.WriteLine("Third-party: RhinoCommon and Eto (McNeel, MIT). See THIRD-PARTY-NOTICES.md. The terrain model reproduces supplied data and is not more accurate than its source.");
		return (Result)0;
	}
}
