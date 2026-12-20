using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;

namespace Terra.Audit;

public sealed record AuditReport(IReadOnlyList<AuditItem> Items, IReadOnlyList<TileInfo> Tiles, double? PlacementDeviation, bool? SeamsExact, bool SeamRatioOk, string SeamDetail, IReadOnlyList<CloudInfo>? Clouds = null, CaptureCensus? Census = null)
{
	public IReadOnlyList<MissingTileInfo> MissingTiles { get; init; } = Array.Empty<MissingTileInfo>();

	/// <summary>The credit the report prints: the job's named credit, else the one recognised from the tiles' provenance, else "" (printed as not recorded).</summary>
	public string Attribution { get; init; } = "";



	public IReadOnlyList<SeamStat> Seams { get; init; } = Array.Empty<SeamStat>();


	public IReadOnlyList<FlatArea> FlatAreas { get; init; } = Array.Empty<FlatArea>();


	public bool HasBlock => Items.Any((AuditItem i) => i.Status == "BLOCK");

	public IReadOnlyList<AuditItem> Warnings => Items.Where((AuditItem i) => i.Status == "WARN").ToList();

	public IEnumerable<Msg> Messages => from i in Items
		where i.Message != null
		select i.Message;
}
