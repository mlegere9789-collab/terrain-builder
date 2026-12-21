using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Terra.Core;

namespace Terra.IO.Download;

public sealed class WmsCapabilities
{
	public string Title { get; init; } = "";


	public int? MaxWidth { get; init; }

	public int? MaxHeight { get; init; }

	public IReadOnlyList<string> GetMapFormats { get; init; } = Array.Empty<string>();


	public string AccessConstraints { get; init; } = "";


	public string Fees { get; init; } = "";


	public IReadOnlyList<WmsLayerInfo> Layers { get; init; } = Array.Empty<WmsLayerInfo>();


	public WmsLayerInfo? Find(string name)
	{
		string name2 = name;
		return Layers.FirstOrDefault((WmsLayerInfo l) => string.Equals(l.Name, name2, StringComparison.Ordinal));
	}

	public IReadOnlyList<string> Similar(string name, int max = 6)
	{
		string name2 = name;
		int num = name2.IndexOf('.');
		int first = ((num > 0) ? num : Math.Min(name2.Length, 4));
		return (from l in Layers
			select l.Name into n
			where Common(n) >= first
			select n).Distinct<string>(StringComparer.Ordinal).OrderByDescending(Common).ThenBy<string, string>((string n) => n, StringComparer.Ordinal)
			.Take(max)
			.ToList();
		int Common(string x)
		{
			int i;
			for (i = 0; i < x.Length && i < name2.Length && char.ToUpperInvariant(x[i]) == char.ToUpperInvariant(name2[i]); i++)
			{
			}
			return i;
		}
	}

	private static string Local(XElement e, string name)
	{
		string name2 = name;
		return e.Elements().FirstOrDefault((XElement c) => c.Name.LocalName == name2)?.Value.Trim() ?? "";
	}

	private static double? Dbl(string s)
	{
		if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
		{
			return null;
		}
		return result;
	}

	private static int? Int(string s)
	{
		if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result <= 0)
		{
			return null;
		}
		return result;
	}

	public static WmsCapabilities Parse(string xml)
	{
		XDocument xDocument;
		try
		{
			xDocument = ParseBounded(xml);
		}
		catch (XmlException)
		{
			throw new IgnDownloadException(ImageryMessages.E621("the capabilities answer is not XML", Short(xml)));
		}
		XElement root = xDocument.Root;
		if (root == null)
		{
			throw new IgnDownloadException(ImageryMessages.E621("the capabilities answer is empty"));
		}
		if (root.Name.LocalName == "ServiceExceptionReport")
		{
			throw new IgnDownloadException(ImageryMessages.E621(ServiceException(xml) ?? "service exception", Short(xml)));
		}
		if (root.Name.LocalName != "WMS_Capabilities" && root.Name.LocalName != "WMT_MS_Capabilities")
		{
			throw new IgnDownloadException(ImageryMessages.E621("the answer is not a WMS capabilities document", Short(xml)));
		}
		XElement xElement = root.Elements().FirstOrDefault((XElement e) => e.Name.LocalName == "Service");
		XElement xElement2 = root.Elements().FirstOrDefault((XElement e) => e.Name.LocalName == "Capability");
		List<string> list = new List<string>();
		XElement xElement3 = xElement2?.Descendants().FirstOrDefault((XElement e) => e.Name.LocalName == "GetMap");
		if (xElement3 != null)
		{
			foreach (XElement item in from e in xElement3.Elements()
				where e.Name.LocalName == "Format"
				select e)
			{
				list.Add(item.Value.Trim());
			}
		}
		List<WmsLayerInfo> list2 = new List<WmsLayerInfo>();
		XElement xElement4 = xElement2?.Elements().FirstOrDefault((XElement e) => e.Name.LocalName == "Layer");
		if (xElement4 != null)
		{
			Walk(xElement4, new List<string>(), list2);
		}
		return new WmsCapabilities
		{
			Title = ((xElement == null) ? "" : Local(xElement, "Title")),
			MaxWidth = ((xElement == null) ? null : Int(Local(xElement, "MaxWidth"))),
			MaxHeight = ((xElement == null) ? null : Int(Local(xElement, "MaxHeight"))),
			GetMapFormats = list,
			AccessConstraints = ((xElement == null) ? "" : Local(xElement, "AccessConstraints")),
			Fees = ((xElement == null) ? "" : Local(xElement, "Fees")),
			Layers = list2
		};
	}

	private static void Walk(XElement layer, List<string> inherited, List<WmsLayerInfo> into)
	{
		List<string> list = new List<string>(inherited);
		foreach (XElement item in from e in layer.Elements()
			where e.Name.LocalName == "CRS" || e.Name.LocalName == "SRS"
			select e)
		{
			string text = item.Value.Trim();
			if (text.Length > 0 && !list.Contains<string>(text, StringComparer.OrdinalIgnoreCase))
			{
				list.Add(text);
			}
		}
		string text2 = Local(layer, "Name");
		if (text2.Length > 0)
		{
			XElement xElement = layer.Elements().FirstOrDefault((XElement e) => e.Name.LocalName == "Attribution");
			into.Add(new WmsLayerInfo(text2, Local(layer, "Title"), list, (xElement == null) ? "" : Local(xElement, "Title"), Dbl(Local(layer, "MinScaleDenominator")), Dbl(Local(layer, "MaxScaleDenominator"))));
		}
		foreach (XElement item2 in from e in layer.Elements()
			where e.Name.LocalName == "Layer"
			select e)
		{
			Walk(item2, list, into);
		}
	}

	public static string? ServiceException(string xml)
	{
		try
		{
			XElement xElement = ParseBounded(xml).Descendants().FirstOrDefault((XElement x) => x.Name.LocalName == "ServiceException");
			if (xElement == null)
			{
				return null;
			}
			string text = ((string?)xElement.Attribute("code")) ?? "";
			string text2 = string.Join(" ", xElement.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
			return (text.Length > 0) ? (text + ": " + text2) : text2;
		}
		catch (XmlException)
		{
			return null;
		}
	}

	/// <summary>
	/// XDocument.Parse after a linear pass that refuses an answer nested deeper than 64 levels: a capabilities document is about 8 levels deep, and building 100,000 nested elements takes the
	/// LINQ to XML parser longer than anyone waits (a hostile service could otherwise hold the plug-in). It throws the XmlException the callers already turn into "the answer is not XML".
	/// </summary>
	private static XDocument ParseBounded(string xml)
	{
		using (XmlReader reader = XmlReader.Create(new System.IO.StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
		{
			while (reader.Read())
			{
				if (reader.Depth > 64)
				{
					throw new XmlException("the XML is nested more than 64 levels deep");
				}
			}
		}
		return XDocument.Parse(xml);
	}

	private static string Short(string s)
	{
		if (s.Length <= 300)
		{
			return s;
		}
		return s.Substring(0, 300);
	}
}
