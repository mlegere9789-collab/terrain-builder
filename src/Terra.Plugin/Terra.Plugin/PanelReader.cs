using System;
using System.Collections.Generic;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;

namespace Terra.Plugin;

internal sealed class PanelReader
{
	private string _jobText = "";

	private Aoi? _aoi;

	internal static string? CurrentJobId(RhinoDoc doc)
	{
		foreach (RhinoObject selectedObject in doc.Objects.GetSelectedObjects(false, false))
		{
			string userString = selectedObject.Attributes.GetUserString("Terra.JobId");
			if (!string.IsNullOrEmpty(userString) && userString != "unlinked" && !string.IsNullOrEmpty(doc.Strings.GetValue("Terra.Job." + userString)))
			{
				return userString;
			}
		}
		string value = doc.Strings.GetValue("Terra.LastJob");
		if (!string.IsNullOrEmpty(value))
		{
			return value;
		}
		return null;
	}

	public PanelSummary Read(RhinoDoc? doc)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0025: Unknown result type (might be due to invalid IL or missing references)
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Expected O, but got Unknown
		if (doc == null)
		{
			return PanelModel.Empty;
		}
		string text = CurrentJobId(doc);
		if (text == null)
		{
			return PanelModel.Empty;
		}
		ObjectEnumeratorSettings val = new ObjectEnumeratorSettings
		{
			NormalObjects = true,
			LockedObjects = true,
			HiddenObjects = true,
			DeletedObjects = false,
			ActiveObjects = true,
			ReferenceObjects = true
		};
		RhinoObject[] array = doc.Objects.FindByUserString("Terra.JobId", text, true, false, true, val);
		if (array == null)
		{
			return PanelModel.Empty;
		}
		List<PanelPart> list = new List<PanelPart>();
		Dictionary<string, string> dictionary = null;
		RhinoObject[] array2 = array;
		foreach (RhinoObject val2 in array2)
		{
			if (val2.Attributes.GetUserString("Terra.Kind") != "terrain")
			{
				continue;
			}
			string name = val2.Attributes.Name ?? "";
			list.Add(new PanelPart(name, val2.Attributes.GetUserString("Terra.Verification") ?? "", val2.Attributes.GetUserString("Terra.GeometryHash") ?? "", FaceCount(val2.Geometry)));
			if (dictionary == null)
			{
				dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
				string[] required = StampKeys.Required;
				foreach (string text2 in required)
				{
					dictionary[text2] = val2.Attributes.GetUserString(text2) ?? "";
				}
			}
		}
		if (list.Count == 0 || dictionary == null)
		{
			return PanelModel.Empty;
		}
		string text3 = doc.Strings.GetValue("Terra.Job." + text) ?? "";
		if (text3 != _jobText)
		{
			_jobText = text3;
			_aoi = null;
			if (text3.Length > 0)
			{
				try
				{
					_aoi = Job.FromJson(text3).Aoi;
				}
				catch (Exception ex) when (((ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
				{
					_aoi = null;
				}
			}
		}
		return PanelModel.Build(dictionary, list, _aoi);
	}

	private static int FaceCount(GeometryBase? g)
	{
		Mesh val = (Mesh)(object)((g is Mesh) ? g : null);
		if (val == null)
		{
			Brep val2 = (Brep)(object)((g is Brep) ? g : null);
			if (val2 != null)
			{
				return val2.Faces.Count;
			}
			return 0;
		}
		return val.Faces.TriangleCount + 2 * val.Faces.QuadCount;
	}
}
