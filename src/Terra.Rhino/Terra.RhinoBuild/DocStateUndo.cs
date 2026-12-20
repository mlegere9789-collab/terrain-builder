using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;

namespace Terra.RhinoBuild;

public static class DocStateUndo
{
	public static bool Remember(RhinoDoc doc, string description, params string[] keys)
	{
		try
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.Ordinal);
			foreach (string text in keys)
			{
				dictionary[text] = doc.Strings.GetValue(text);
			}
			doc.AddCustomUndoEvent(description, (EventHandler<CustomUndoEventArgs>)Handler, (object)dictionary);
			return true;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	/// <summary>The same as <see cref="Remember"/> for every entry whose key starts with one of the prefixes, including entries that do not exist yet: an Undo removes what was written since and puts back what was there; a Redo does the reverse.</summary>
	public static bool RememberPrefixed(RhinoDoc doc, string description, params string[] prefixes)
	{
		try
		{
			doc.AddCustomUndoEvent(description, (EventHandler<CustomUndoEventArgs>)PrefixHandler, (object)new PrefixState(prefixes, CapturePrefixed(doc, prefixes)));
			return true;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	/// <summary>Registers the document's Rhino sun with the undo record: Undo puts the sun back as it was now, Redo moves it again (the sun is document state, but not part of Rhino's object undo).</summary>
	public static bool RememberSun(RhinoDoc doc, string description)
	{
		try
		{
			Rhino.Render.Sun sun = doc.Lights.Sun;
			if (sun == null)
			{
				return false;
			}
			Rhino.Render.Sun copy = new Rhino.Render.Sun();
			copy.CopyFrom(sun);
			doc.AddCustomUndoEvent(description, (EventHandler<CustomUndoEventArgs>)SunHandler, (object)copy);
			return true;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static void SunHandler(object? sender, CustomUndoEventArgs e)
	{
		if (!(e.Tag is Rhino.Render.Sun saved))
		{
			return;
		}
		Rhino.Render.Sun sun = e.Document.Lights.Sun;
		if (sun == null)
		{
			return;
		}
		Rhino.Render.Sun now = new Rhino.Render.Sun();
		now.CopyFrom(sun);
		sun.CopyFrom(saved);
		saved.Dispose();
		e.Document.AddCustomUndoEvent(e.ActionDescription, (EventHandler<CustomUndoEventArgs>)SunHandler, (object)now);
		e.Document.Views.Redraw();
	}

	/// <summary>Registers the document's earth anchor point (the geo-location) with the undo record, as <see cref="RememberSun"/> does for the sun.</summary>
	public static bool RememberEarthAnchor(RhinoDoc doc, string description)
	{
		try
		{
			doc.AddCustomUndoEvent(description, (EventHandler<CustomUndoEventArgs>)AnchorHandler, (object)CopyAnchor(doc.EarthAnchorPoint));
			return true;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static EarthAnchorPoint CopyAnchor(EarthAnchorPoint a)
	{
		return new EarthAnchorPoint
		{
			EarthBasepointLatitude = a.EarthBasepointLatitude,
			EarthBasepointLongitude = a.EarthBasepointLongitude,
			EarthBasepointElevation = a.EarthBasepointElevation,
			EarthBasepointElevationZero = a.EarthBasepointElevationZero,
			ModelBasePoint = a.ModelBasePoint,
			ModelNorth = a.ModelNorth,
			ModelEast = a.ModelEast,
			Name = a.Name,
			Description = a.Description
		};
	}

	private static void AnchorHandler(object? sender, CustomUndoEventArgs e)
	{
		if (!(e.Tag is EarthAnchorPoint saved))
		{
			return;
		}
		EarthAnchorPoint now = CopyAnchor(e.Document.EarthAnchorPoint);
		e.Document.EarthAnchorPoint = saved;
		saved.Dispose();
		e.Document.AddCustomUndoEvent(e.ActionDescription, (EventHandler<CustomUndoEventArgs>)AnchorHandler, (object)now);
	}

	private sealed class PrefixState
	{
		public readonly string[] Prefixes;

		public readonly Dictionary<string, string> Values;

		public PrefixState(string[] prefixes, Dictionary<string, string> values)
		{
			Prefixes = prefixes;
			Values = values;
		}
	}

	private static Dictionary<string, string> CapturePrefixed(RhinoDoc doc, string[] prefixes)
	{
		List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
		for (int i = 0; i < doc.Strings.Count; i++)
		{
			string key = doc.Strings.GetKey(i);
			if (key != null)
			{
				entries.Add(new KeyValuePair<string, string>(key, doc.Strings.GetValue(key)));
			}
		}
		return Terra.Core.DocTextState.Capture(entries, prefixes);
	}

	private static void PrefixHandler(object? sender, CustomUndoEventArgs e)
	{
		if (!(e.Tag is PrefixState state))
		{
			return;
		}
		RhinoDoc document = e.Document;
		Dictionary<string, string> now = CapturePrefixed(document, state.Prefixes);
		Terra.Core.DocTextState.Plan(now, state.Values, state.Prefixes, out var toDelete, out var toSet);
		foreach (string key in toDelete)
		{
			document.Strings.Delete(key);
		}
		foreach (KeyValuePair<string, string> kv in toSet)
		{
			document.Strings.SetString(kv.Key, kv.Value);
		}
		document.AddCustomUndoEvent(e.ActionDescription, (EventHandler<CustomUndoEventArgs>)PrefixHandler, (object)new PrefixState(state.Prefixes, now));
	}

	private static void Handler(object? sender, CustomUndoEventArgs e)
	{
		if (!(e.Tag is Dictionary<string, string> dictionary))
		{
			return;
		}
		RhinoDoc document = e.Document;
		Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, string> item in dictionary)
		{
			dictionary2[item.Key] = document.Strings.GetValue(item.Key);
			if (item.Value == null)
			{
				document.Strings.Delete(item.Key);
			}
			else
			{
				document.Strings.SetString(item.Key, item.Value);
			}
		}
		document.AddCustomUndoEvent(e.ActionDescription, (EventHandler<CustomUndoEventArgs>)Handler, (object)dictionary2);
	}
}
