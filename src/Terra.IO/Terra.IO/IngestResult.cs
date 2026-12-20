using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.IO;

public sealed class IngestResult
{
	public List<IngestItem> Items { get; } = new List<IngestItem>();


	public List<Msg> Messages { get; } = new List<Msg>();


	public List<ZipReport> Zips { get; } = new List<ZipReport>();


	public IEnumerable<IngestItem> Elevation => Items.Where((IngestItem i) => i.Kind == InputKind.Elevation);

	public IEnumerable<IngestItem> PointClouds => Items.Where((IngestItem i) => i.Kind == InputKind.PointCloud);

	public IEnumerable<IngestItem> Photos => Items.Where((IngestItem i) => i.Kind == InputKind.Photo);
}
