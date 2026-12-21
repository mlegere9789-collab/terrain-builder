using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;

namespace Terra.IO;

public sealed class PointCloudSet : IDisposable
{
	public List<IPointCloudSource> Files { get; } = new List<IPointCloudSource>();


	public List<CloudInfo> Infos { get; } = new List<CloudInfo>();

	/// <summary>The files whose own coordinates were in a unit other than the metre (feet ...) and are presented in metres.</summary>
	public List<CloudUnits> Conversions { get; } = new List<CloudUnits>();


	public static PointCloudSet Open(IEnumerable<string> paths, bool census = true, CancellationToken ct = default(CancellationToken), InputFormatOptions? options = null, Func<string, (string? Crs, string? Vertical)>? defaults = null)
	{
		PointCloudSet pointCloudSet = new PointCloudSet();
		foreach (string item in paths.OrderBy<string, string>((string p) => p, StringComparer.Ordinal))
		{
			string fileName = Path.GetFileName(item);
			IgnNameParser.TryParse(fileName, out IgnName name);
			long num = 0L;
			string sha = "";
			try
			{
				num = new FileInfo(item).Length;
				sha = Hashing.Sha256File(item);
				IPointCloudSource pointCloudSource = PointCloudReaders.Open(item, options);
				string text = pointCloudSource.Crs;
				string text2 = pointCloudSource.Vertical;
				string crsBasis = pointCloudSource.CrsBasis;
				bool flag = false;
				var (text3, value) = defaults?.Invoke(item) ?? (null, null);
				if (text.Length == 0 && !string.IsNullOrWhiteSpace(text3))
				{
					text = text3;
					crsBasis = "job CRS (the file states none)";
					flag = true;
				}
				if (text2.Length == 0 && !string.IsNullOrWhiteSpace(value) && flag)
				{
					text2 = "";
				}
				// a coordinate system whose unit is not the metre (feet ...): the points are presented in metres from here on, with the metre equivalent of the same projection
				IPointCloudSource raw = pointCloudSource;
				Terra.Geodesy.CrsUnitFactors units = Terra.Geodesy.LengthUnits.FactorsOf(text, text2);
				string originalCrs = "";
				if (units.NeedsConversion)
				{
					originalCrs = text;
					pointCloudSource = new UnitScaledPointCloud(pointCloudSource, units, text);
					text = pointCloudSource.Crs;
					text2 = Terra.Geodesy.LengthUnits.MetreEquivalent(text2);
					crsBasis += (crsBasis.Length > 0 ? "; " : "") + "converted from " + Terra.Geodesy.LengthUnits.DescribeUnit(units.Horizontal) + " to metres";
				}
				PointCensus census2 = null;
				if (census)
				{
					census2 = pointCloudSource.Census(null, ct);
				}
				pointCloudSet.Files.Add(pointCloudSource);
				int classlessAs = ((!pointCloudSource.HasClassification) ? Math.Max(0, Math.Min(255, options?.ClasslessAs ?? 2)) : 0);
				pointCloudSet.Infos.Add(new CloudInfo(item, fileName, (raw as PointCloudFile)?.Header, raw.IsCompressedLaz(), raw is PointCloudFile pointCloudFile && pointCloudFile.IsCopc, sha, text, crsBasis, text2, census2, name, null, num, pointCloudSource.FormatName, pointCloudSource.PointCount, pointCloudSource.Bounds, flag, pointCloudSource.HasClassification, classlessAs, (raw as PlyPointCloud)?.FaceCount ?? 0));
				if (units.NeedsConversion)
				{
					pointCloudSet.Conversions.Add(new CloudUnits(item, units.Horizontal, units.Vertical, originalCrs));
				}
			}
			catch (TerraException ex)
			{
				pointCloudSet.Infos.Add(new CloudInfo(item, fileName, null, Compressed: false, Copc: false, sha, "", "", "", null, name, ex.Msg, num, "", 0L, null, CrsAssumed: false, HasClassification: true, 0, 0L));
			}
			catch (IOException ex2)
			{
				pointCloudSet.Infos.Add(new CloudInfo(item, fileName, null, Compressed: false, Copc: false, sha, "", "", "", null, name, Messages.E102(0L, num, ex2.Message), num, "", 0L, null, CrsAssumed: false, HasClassification: true, 0, 0L));
			}
		}
		return pointCloudSet;
	}

	public void Dispose()
	{
		foreach (IPointCloudSource file in Files)
		{
			file.Dispose();
		}
		Files.Clear();
	}

	public PointSet Read(PointQuery q, CancellationToken ct = default(CancellationToken))
	{
		PointSet pointSet = new PointSet();
		foreach (IPointCloudSource file in Files)
		{
			if (file.Bounds.Meets(q) || (file is PointCloudFile unbounded && unbounded.BoundsUnknown))
			{
				pointSet.AddRange(file.Read(q, ct));
			}
		}
		return pointSet;
	}
}
