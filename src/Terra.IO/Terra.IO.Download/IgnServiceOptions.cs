using System.Collections.Generic;

namespace Terra.IO.Download;

public sealed class IgnServiceOptions
{
	public string WfsUrl { get; set; } = "https://data.geopf.fr/wfs/ows";


	public string WfsVersion { get; set; } = "2.0.0";


	public Dictionary<IgnProduct, string> Layers { get; set; } = new Dictionary<IgnProduct, string>
	{
		[IgnProduct.PointCloud] = "IGNF_LIDAR-HD_METADONNEE:metadata",
		[IgnProduct.Mnt] = "IGNF_LIDAR-HD_METADONNEE:metadata",
		[IgnProduct.Mns] = "IGNF_LIDAR-HD_METADONNEE:metadata",
		[IgnProduct.Mnh] = "IGNF_LIDAR-HD_METADONNEE:metadata"
	};


	public Dictionary<IgnProduct, string> UrlFields { get; set; } = new Dictionary<IgnProduct, string>
	{
		[IgnProduct.PointCloud] = "url_npl",
		[IgnProduct.Mnt] = "url_mnt",
		[IgnProduct.Mns] = "url_mns",
		[IgnProduct.Mnh] = "url_mnh"
	};


	public string NameField { get; set; } = "name";


	public string UrlField { get; set; } = "url";


	public string SortField { get; set; } = "coordonnees_nw";


	public string[] UpgradeHttpHosts { get; set; } = new string[1] { "data.geopf.fr" };


	public int PageSize { get; set; } = 500;


	public bool AllowInsecureHttp { get; set; }

	public string UserAgent { get; set; } = "TerrainBuilder/" + Terra.Core.ProductVersion.Short + " (IGN LiDAR HD download assistant)";


	public int MaxRedirects { get; set; } = 5;

}
