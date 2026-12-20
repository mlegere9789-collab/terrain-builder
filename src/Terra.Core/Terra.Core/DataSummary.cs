using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class DataSummary
{
	private static string S(bool fr, string key, params object[] args)
	{
		string value;
		string text = ((Localization.Table(fr ? "fr" : "en").TryGetValue(key, out value) && value.Length > 0) ? value : Localization.Table("en")[key]);
		if (args.Length != 0)
		{
			return string.Format(CultureInfo.InvariantCulture, text, args);
		}
		return text;
	}

	private static string Dec(double v, bool fr, string fmt = "0.###")
	{
		string text = v.ToString(fmt, CultureInfo.InvariantCulture);
		if (!fr)
		{
			return text;
		}
		return text.Replace('.', ',');
	}

	public static string Count(long n, bool fr)
	{
		string text = n.ToString("N0", CultureInfo.InvariantCulture);
		if (!fr)
		{
			return text;
		}
		return text.Replace(',', '\u00a0');
	}

	public static string PointsTotal(long n, bool fr)
	{
		if (n < 1000000)
		{
			return S(fr, "data.sum.points", Count(n, fr));
		}
		return S(fr, "data.sum.points.m", Dec((double)n / 1000000.0, fr, "0.0"));
	}

	public static string CrsLabel(string crs)
	{
		string text = (crs ?? "").Trim();
		if (text.Length == 0)
		{
			return "";
		}
		string text2 = text.ToUpperInvariant();
		bool flag;
		switch (text2)
		{
		case "LAMB93":
		case "LAMBERT-93":
		case "LAMBERT93":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag && !text2.Contains("2154"))
		{
			return text;
		}
		return "Lambert-93";
	}

	public static DataSummaryResult Build(IReadOnlyList<DataFileInfo> files, bool french)
	{
		List<string> list = new List<string>();
		List<TileLine> list2 = new List<TileLine>();
		List<FailureRow> list3 = new List<FailureRow>();
		List<DataFileInfo> list4 = files.Where((DataFileInfo f) => f.Kind == DataKind.Elevation && f.Problem.Length == 0 && f.Level != "BLOCK").ToList();
		List<DataFileInfo> list5 = files.Where((DataFileInfo f) => f.Kind == DataKind.PointCloud && f.Problem.Length == 0 && f.Level != "BLOCK").ToList();
		List<DataFileInfo> list6 = files.Where((DataFileInfo f) => f.Kind == DataKind.Photo).ToList();
		foreach (DataFileInfo item in files.Where((DataFileInfo f) => f.Problem.Length > 0 || f.Level == "BLOCK").Where(delegate(DataFileInfo f)
		{
			DataKind kind = f.Kind;
			return ((uint)kind <= 1u || kind == DataKind.Other) ? true : false;
		}))
		{
			list3.Add(Failure(item, french));
		}
		if (list4.Count > 0)
		{
			string text = ((list4.Count == 1) ? S(french, "data.sum.tile.one") : S(french, "data.sum.tile.many", list4.Count));
			List<string> list7 = new List<string>();
			List<string> list8 = (from f in list4
				select (f.Origin + " " + f.Product).Trim() into x
				where x.Length > 0
				select x).Distinct().ToList();
			if (list8.Count > 0)
			{
				list7.Add(string.Join(" + ", list8));
			}
			List<double> list9 = (from x in (from f in list4
					where f.StepMeters.HasValue
					select f.StepMeters.Value).Distinct()
				orderby x
				select x).ToList();
			if (list9.Count > 0)
			{
				list7.Add(S(french, "data.sum.grid", string.Join(" / ", list9.Select((double x) => Dec(x, french)))));
			}
			List<string> list10 = (from f in list4
				select CrsLabel(f.Crs) into x
				where x.Length > 0
				select x).Distinct().ToList();
			if (list10.Count > 0)
			{
				list7.Add(string.Join(" / ", list10));
			}
			long num = list4.Sum((DataFileInfo f) => f.Sidecar?.Points ?? f.Points);
			string text2 = text + ((list7.Count > 0) ? (" (" + string.Join(", ", list7) + ")") : "");
			if (num > 0)
			{
				text2 = text2 + ", " + PointsTotal(num, french);
			}
			list.Add(text2 + ", " + Status(list4));
			foreach (DataFileInfo item2 in list4.OrderBy<DataFileInfo, string>((DataFileInfo f) => f.Path, StringComparer.Ordinal))
			{
				list2.Add(new TileLine(item2.Path, TileText(item2, french)));
			}
			int num2 = list4.Count((DataFileInfo f) => f.Sidecar == null && !f.SidecarUnreadable);
			int num3 = list4.Count((DataFileInfo f) => f.SidecarUnreadable);
			if (num2 > 0 && num2 < list4.Count)
			{
				list.Add(S(french, "data.sum.nosidecar", num2));
			}
			if (num3 > 0)
			{
				list.Add(S(french, "data.sum.badsidecar", num3));
			}
		}
		if (list5.Count > 0)
		{
			long num4 = list5.Sum((DataFileInfo f) => f.Points);
			list.Add(((list5.Count == 1) ? S(french, "data.sum.cloud.one") : S(french, "data.sum.cloud.many", list5.Count)) + ((num4 > 0) ? (", " + PointsTotal(num4, french)) : "") + ", " + Status(list5));
			foreach (DataFileInfo item3 in list5.OrderBy<DataFileInfo, string>((DataFileInfo f) => f.Path, StringComparer.Ordinal))
			{
				list2.Add(new TileLine(item3.Path, TileText(item3, french)));
			}
		}
		if (list6.Count > 0)
		{
			list.Add((list6.Count == 1) ? S(french, "data.sum.photo.one") : S(french, "data.sum.photo.many", list6.Count));
		}
		if (list.Count == 0 && list3.Count == 0)
		{
			list.Add(S(french, "data.sum.empty"));
		}
		if (list3.Count > 0)
		{
			list.Add((list3.Count == 1) ? S(french, "data.sum.failed.one") : S(french, "data.sum.failed.many", list3.Count));
		}
		return new DataSummaryResult(list, list2, list3);
		string Status(IEnumerable<DataFileInfo> group)
		{
			List<DataFileInfo> source = group.ToList();
			int num5 = source.Count((DataFileInfo f) => f.Level == "WARN");
			int num6 = source.Count((DataFileInfo f) => f.Level.Length == 0);
			if (num5 <= 0)
			{
				if (num6 <= 0)
				{
					return S(french, "data.sum.fine");
				}
				return S(french, "data.sum.pending", num6);
			}
			return S(french, "data.sum.check", num5);
		}
	}

	public static string TileText(DataFileInfo f, bool french)
	{
		bool fr = french;
		SidecarFacts sidecar = f.Sidecar;
		List<string> list = new List<string>();
		string text = ((sidecar != null && sidecar.TileKey.Length > 0) ? sidecar.TileKey : f.NameTileKey);
		string text2 = ((f.Kind == DataKind.PointCloud) ? S(fr, "data.line.cloud") : S(fr, "data.line.tile"));
		list.Add((text.Length > 0) ? (text2 + " " + text) : ((f.FileName.Length > 0) ? (text2 + " " + f.FileName) : text2));
		string text3 = (f.Origin + " " + f.Product).Trim();
		if (text3.Length > 0)
		{
			list.Add(text3);
		}
		if (f.StepMeters.HasValue)
		{
			list.Add(Dec(f.StepMeters.Value, fr) + " m");
		}
		if (sidecar != null)
		{
			if (sidecar.AcquisitionStart.Length > 0 && sidecar.AcquisitionEnd.Length > 0 && sidecar.AcquisitionStart != sidecar.AcquisitionEnd)
			{
				list.Add(S(fr, "data.line.acq.range", sidecar.AcquisitionStart, sidecar.AcquisitionEnd));
			}
			else if (sidecar.AcquisitionStart.Length > 0 || sidecar.AcquisitionEnd.Length > 0)
			{
				list.Add(S(fr, "data.line.acq.one", (sidecar.AcquisitionStart.Length > 0) ? sidecar.AcquisitionStart : sidecar.AcquisitionEnd));
			}
			if (sidecar.Sensors.Count > 0)
			{
				list.Add(S(fr, "data.line.sensor", string.Join(", ", sidecar.Sensors)));
			}
			if (sidecar.EditionDate.Length > 0)
			{
				list.Add(S(fr, "data.line.edition", sidecar.EditionDate));
			}
		}
		long num = sidecar?.Points ?? f.Points;
		if (num > 0)
		{
			list.Add(S(fr, "data.sum.points", Count(num, fr)));
		}
		if (f.Level == "WARN" && f.Detail.Length > 0)
		{
			list.Add(S(fr, "data.line.check", f.Detail));
		}
		return string.Join(" | ", list);
	}

	public static IReadOnlyList<string> Details(DataFileInfo f, bool french)
	{
		bool fr = french;
		List<string> list = new List<string>();
		SidecarFacts sidecar = f.Sidecar;
		if (sidecar == null)
		{
			if (f.SidecarUnreadable)
			{
				list.Add(S(fr, "data.detail.unreadable"));
			}
			else
			{
				list.Add(S(fr, "data.detail.none"));
			}
			return list;
		}
		if (sidecar.Mission.Length > 0)
		{
			list.Add(S(fr, "data.detail.mission", sidecar.Mission) + ((sidecar.Acquirer.Length > 0) ? (" " + S(fr, "data.detail.by", sidecar.Acquirer + ((sidecar.Contractor.Length > 0) ? (" (" + sidecar.Contractor + ")") : ""))) : ""));
		}
		if (sidecar.HeightSystem.Length > 0 || sidecar.PlaneSystem.Length > 0)
		{
			list.Add(S(fr, "data.detail.systems", (sidecar.PlaneSystem.Length > 0) ? CrsLabel(sidecar.PlaneSystem) : "?", (sidecar.HeightSystem.Length > 0) ? sidecar.HeightSystem : "?"));
		}
		if (sidecar.ClassificationAutomatic.Length > 0 || sidecar.ClassificationManual.Length > 0)
		{
			list.Add(S(fr, "data.detail.class", (sidecar.ClassificationAutomatic.Length > 0) ? sidecar.ClassificationAutomatic : "-", (sidecar.ClassificationManual.Length > 0 && sidecar.ClassificationManual != "NR") ? sidecar.ClassificationManual : S(fr, "data.detail.none.word")));
		}
		return list;
	}

	public static FailureRow Failure(DataFileInfo f, bool french)
	{
		bool fr = french;
		string text = ((f.Problem.Length > 0) ? f.Problem : ((f.Kind == DataKind.Other) ? "unrecognised" : "unreadable"));
		bool flag;
		switch (text)
		{
		case "missing":
		case "nogeo":
		case "unreadable":
		case "unrecognised":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			text = "unreadable";
		}
		return new FailureRow((f.FileName.Length > 0) ? f.FileName : f.Path, S(fr, "data.fail." + text), S(fr, "data.fail." + text + ".next"));
	}
}
