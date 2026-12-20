using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Mosaic;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class DataOpsReport
{
	public static List<string> AllStamps(DataOpsState? st, MosaicSource? mosaic)
	{
		List<string> list = new List<string>();
		if (st != null)
		{
			list.AddRange(st.Stamps);
		}
		if (mosaic != null && mosaic.IsModified)
		{
			list.Add("SEAMBLEND");
		}
		return list;
	}

	public static bool[]? VertexMask(SurfaceResult top, bool[]? nodeMask, int totalVertices)
	{
		if (nodeMask == null)
		{
			return null;
		}
		bool[] array = new bool[totalVertices];
		bool flag = false;
		GridWindow window = top.Window;
		for (int i = 0; i < window.Rows; i++)
		{
			for (int j = 0; j < window.Cols; j++)
			{
				if (nodeMask[i * window.Cols + j])
				{
					int num = top.NodeToVertex.Get(window.Col0 + j, window.Row0 + i);
					if (num >= 0 && num < totalVertices)
					{
						array[num] = true;
						flag = true;
					}
				}
			}
		}
		if (!flag)
		{
			return null;
		}
		return array;
	}

	public static bool[]? FaceMask(bool[]? vertexMask, int[] tris)
	{
		if (vertexMask == null)
		{
			return null;
		}
		bool[] array = new bool[tris.Length / 3];
		bool flag = false;
		for (int i = 0; i < array.Length; i++)
		{
			if (vertexMask[tris[3 * i]] || vertexMask[tris[3 * i + 1]] || vertexMask[tris[3 * i + 2]])
			{
				array[i] = true;
				flag = true;
			}
		}
		if (!flag)
		{
			return null;
		}
		return array;
	}

	public static VerificationReport WithMaskNotes(VerificationReport r, PartDataOps? pd, DataOpsState? st, StyleOptions style)
	{
		if (pd == null)
		{
			return r;
		}
		List<string> list = r.Notes.ToList();
		if (pd.FilledNodeCount > 0)
		{
			list.Add(System.FormattableString.Invariant($"{pd.FilledNodeCount:N0} node(s) are NOT source data: they were filled ({st?.Fill?.Method.ToString() ?? "constant / average fill"}). ") + (pd.FilledLayerOn ? ("They are flagged in the per-node, per-vertex and per-face masks, belong on the layer '" + pd.FilledLayer + "'" + (style.Masks.ColorFilled ? (" and are coloured " + style.Masks.FilledColor) : "") + ".") : ("The mask layer is OFF (not recommended): they are not separated onto a layer, an OBJ group or a mask product" + (style.Masks.ColorFilled ? ("; they are still coloured " + style.Masks.FilledColor) : "") + "; the count above is the only record of them.")) + ((st?.Fill != null) ? (" " + st.Fill.Describe()) : ""));
		}
		if (pd.WaterNodeCount > 0)
		{
			string[] obj = new string[6]
			{
				System.FormattableString.Invariant($"{pd.WaterNodeCount:N0} node(s) were detected as water (near-zero flat area)"),
				null,
				null,
				null,
				null,
				null
			};
			WaterReport waterReport = st?.Water;
			obj[1] = (((object)waterReport != null && waterReport.Flattened > 0) ? " and flattened to 0 m" : ", heights unchanged");
			obj[2] = "; mask layer '";
			obj[3] = pd.WaterLayer;
			obj[4] = "'";
			obj[5] = (style.Masks.ColorWater ? (", coloured " + style.Masks.WaterColor + ".") : ".");
			list.Add(string.Concat(obj));
		}
		if (pd.MeshQuality != null)
		{
			list.Add(pd.MeshQuality.Describe());
		}
		if (list.Count != r.Notes.Count)
		{
			return r with
			{
				Notes = list
			};
		}
		return r;
	}

	public static string LayerName(string layer, IReadOnlyList<string> stamps)
	{
		if (stamps.Count == 0)
		{
			return layer;
		}
		int num = layer.LastIndexOf("::", StringComparison.Ordinal);
		object obj;
		if (num < 0)
		{
			obj = "";
		}
		else
		{
			int num2 = num;
			obj = layer.Substring(num2, layer.Length - num2);
		}
		string text = (string)obj;
		string text2 = ((num >= 0) ? layer.Substring(0, num) : layer);
		foreach (string stamp in stamps)
		{
			if (!text2.Contains("::" + stamp))
			{
				text2 = text2 + "::" + stamp;
			}
		}
		return text2 + text;
	}

	public static VerificationReport Annotate(VerificationReport r, DataOpsState? st, MosaicSource? mosaic)
	{
		List<string> list = AllStamps(st, mosaic);
		if (list.Count == 0)
		{
			return r;
		}
		string tag = string.Join(" + ", list);
		List<string> list2 = new List<string>();
		if (st?.Smoothing != null)
		{
			list2.Add(st.Smoothing.Describe());
		}
		WaterReport waterReport = st?.Water;
		if ((object)waterReport != null && waterReport.Flattened > 0)
		{
			list2.Add(waterReport.Describe());
		}
		if (mosaic != null && mosaic.IsModified)
		{
			list2.Add(System.FormattableString.Invariant($"SEAM-BLENDED: heights within {mosaic.BlendStats.First().Width} nodes of {mosaic.BlendStats.Count} tile seam(s) changed by up to {mosaic.MaxBlendChange:G6} m."));
		}
		double change = Math.Max(st?.MaxChangeFromSource ?? 0.0, mosaic?.MaxBlendChange ?? 0.0);
		List<Guarantee> guarantees = r.Guarantees.Select(delegate(Guarantee g)
		{
			if (g.Id == "AC-1")
			{
				return g with
				{
					Status = (g.Failed ? "FAIL" : "INFO"),
					Detail = System.FormattableString.Invariant($"BROKEN BY DESIGN - this model is {tag}: its heights are NOT the source heights (up to {change:G6} m different). Compared with the {tag} source: {g.Detail}")
				};
			}
			return (g.Id == "AC-5") ? g with
			{
				Detail = g.Detail + " [measured against the " + tag + " source, not against the original data]"
			} : g;
		}).ToList();
		List<string> list3 = r.Notes.ToList();
		list3.AddRange(list2.Select((string l) => l));
		list3.Add(System.FormattableString.Invariant($"This model is labelled {tag}: it does not reproduce the supplied elevation data (maximum difference from the source {change:G6} m). The verification above compares it with the modified source."));
		return r with
		{
			Guarantees = guarantees,
			Notes = list3
		};
	}
}
